using System;
using System.Collections.Generic;
using System.Linq;
using ApartmentManager.DAL;
using ApartmentManager.Utilities;
using Microsoft.Data.SqlClient;
using Serilog;

namespace ApartmentManager.BLL;

public class SystemAlertItem
{
    public string Category { get; set; } = "Invoices"; // Invoices | Contracts | Maintenance
    public string Priority { get; set; } = "Upcoming"; // Urgent | Upcoming
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string TargetPage { get; set; } = "invoices";
    public int TargetEntityId { get; set; }
    public int? ApartmentId { get; set; }
    public string ApartmentCode { get; set; } = string.Empty;
    public int? RecipientUserId { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientEmail { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>
/// Scans Invoices, Contracts, and MaintenanceSchedules for automated non-duplicate daily alerts.
/// </summary>
public static class NotificationScannerService
{
    private static DateTime _lastAutoScanDate = DateTime.MinValue;

    public static (int InvoicesAlerts, int ContractsAlerts, int MaintenanceAlerts, int CreatedNotifications) ScanAndCreateDailyAlerts(
        int? executedByUserId = null,
        bool force = false)
    {
        if (!force && _lastAutoScanDate.Date == DateTime.Today)
        {
            var existing = BuildAllAlerts();
            return (
                existing.Count(a => a.Category == "Invoices"),
                existing.Count(a => a.Category == "Contracts"),
                existing.Count(a => a.Category == "Maintenance"),
                0);
        }

        var alerts = BuildAllAlerts();
        int created = 0;

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            connection.Open();

            // Fetch today's existing notification titles to prevent duplicates
            var todayTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = new SqlCommand(
                "SELECT Title FROM dbo.Notifications WHERE CAST(CreatedAt AS DATE) = CAST(GETDATE() AS DATE);", connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (!reader.IsDBNull(0))
                    {
                        todayTitles.Add(reader.GetString(0));
                    }
                }
            }

            foreach (var alert in alerts)
            {
                if (todayTitles.Contains(alert.Title))
                {
                    continue;
                }

                string notifType = alert.Category switch
                {
                    "Invoices" => "Invoice",
                    "Contracts" => "Contract",
                    _ => "Maintenance"
                };
                string priority = alert.Priority == "Urgent" ? "High" : "Normal";

                const string insertSql = @"
INSERT INTO dbo.Notifications (UserID, Title, Message, Type, Priority, IsRead, Status, CreatedAt)
VALUES (@UserID, @Title, @Message, @Type, @Priority, 0, N'Sent', GETDATE());";

                using var insertCmd = new SqlCommand(insertSql, connection);
                insertCmd.Parameters.AddWithValue("@UserID", alert.RecipientUserId.HasValue && alert.RecipientUserId.Value > 0 ? alert.RecipientUserId.Value : DBNull.Value);
                insertCmd.Parameters.AddWithValue("@Title", alert.Title);
                insertCmd.Parameters.AddWithValue("@Message", alert.Message);
                insertCmd.Parameters.AddWithValue("@Type", notifType);
                insertCmd.Parameters.AddWithValue("@Priority", priority);
                insertCmd.ExecuteNonQuery();

                todayTitles.Add(alert.Title);
                created++;
            }

            _lastAutoScanDate = DateTime.Today;

            if (created > 0)
            {
                AuditLogDAL.LogAction(executedByUserId, "ScanAlerts", "Notifications",
                    description: $"Quét cảnh báo tự động: tạo mới {created} thông báo nhắc hạn.");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error running NotificationScannerService daily scan");
        }

        return (
            alerts.Count(a => a.Category == "Invoices"),
            alerts.Count(a => a.Category == "Contracts"),
            alerts.Count(a => a.Category == "Maintenance"),
            created);
    }

    public static List<SystemAlertItem> GetRoleScopedAlerts(UserSession? session)
    {
        var all = BuildAllAlerts();
        if (session == null)
        {
            return new List<SystemAlertItem>();
        }

        string role = (session.RoleName ?? string.Empty).Trim();
        bool isResident = role.Equals("Resident", StringComparison.OrdinalIgnoreCase) ||
                          role.Equals("Cư dân", StringComparison.OrdinalIgnoreCase);
        bool isMaintenance = role.Equals("Kỹ thuật", StringComparison.OrdinalIgnoreCase) ||
                             role.Equals("Technician", StringComparison.OrdinalIgnoreCase) ||
                             role.Equals("Maintenance", StringComparison.OrdinalIgnoreCase);

        if (isResident)
        {
            var resident = ResidentDAL.GetResidentByUserID(session.UserID);
            int aptId = resident?.ApartmentID ?? -1;
            return all
                .Where(a => (a.ApartmentId.HasValue && a.ApartmentId.Value == aptId) ||
                            (a.RecipientUserId.HasValue && a.RecipientUserId.Value == session.UserID))
                .Select(a =>
                {
                    if (a.Category == "Invoices") a.TargetPage = "my-invoices";
                    else if (a.Category == "Contracts") a.TargetPage = "apartment-info";
                    else a.TargetPage = "send-complaint";
                    return a;
                })
                .ToList();
        }

        if (isMaintenance)
        {
            return all.Where(a => a.Category == "Maintenance").ToList();
        }

        return all;
    }

    private static List<SystemAlertItem> BuildAllAlerts()
    {
        var alerts = new List<SystemAlertItem>();

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            connection.Open();

            // 1. Invoices due within 5 days or overdue
            const string invSql = @"
SELECT i.InvoiceID, i.ApartmentID, a.ApartmentCode, i.TotalAmount, ISNULL(i.PaidAmount, 0),
       i.DueDate, i.[Month], i.[Year], res.UserID, ISNULL(res.FullName, N'Cư dân'), ISNULL(res.Email, N'')
FROM dbo.Invoices i
INNER JOIN dbo.Apartments a ON a.ApartmentID = i.ApartmentID
OUTER APPLY (
    SELECT TOP 1 r.UserID, r.FullName, r.Email
    FROM dbo.Residents r
    WHERE r.ApartmentID = i.ApartmentID AND r.Status = N'Active'
    ORDER BY CASE WHEN r.RelationshipWithOwner IN (N'Chủ hộ', N'Owner') THEN 0 ELSE 1 END, r.ResidentID
) res
WHERE ISNULL(i.PaymentStatus, N'Unpaid') NOT IN (N'Paid', N'Cancelled', N'Đã thanh toán')
  AND (i.TotalAmount - ISNULL(i.PaidAmount, 0)) > 0
  AND i.DueDate <= DATEADD(DAY, 5, CAST(GETDATE() AS DATE))
ORDER BY i.DueDate ASC;";

            using (var cmd = new SqlCommand(invSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int invId = reader.GetInt32(0);
                    int aptId = reader.GetInt32(1);
                    string aptCode = reader.GetString(2);
                    decimal remaining = reader.GetDecimal(3) - reader.GetDecimal(4);
                    DateTime due = reader.GetDateTime(5);
                    int month = reader.GetInt32(6);
                    int year = reader.GetInt32(7);
                    int? userId = reader.IsDBNull(8) ? null : reader.GetInt32(8);
                    string resName = reader.GetString(9);
                    string resEmail = reader.GetString(10);

                    bool overdue = due.Date < DateTime.Today;
                    string tag = overdue ? "QUÁ HẠN" : "SẮP ĐẾN HẠN";
                    alerts.Add(new SystemAlertItem
                    {
                        Category = "Invoices",
                        Priority = overdue ? "Urgent" : "Upcoming",
                        Title = $"[Hóa đơn {tag}] Căn {aptCode} - T{month:00}/{year}",
                        Message = $"Hóa đơn #{invId} ({aptCode}) còn nợ {remaining:N0} VNĐ, hạn thanh toán {due:dd/MM/yyyy}.",
                        TargetPage = "invoices",
                        TargetEntityId = invId,
                        ApartmentId = aptId,
                        ApartmentCode = aptCode,
                        RecipientUserId = userId,
                        RecipientName = resName,
                        RecipientEmail = resEmail,
                        DueDate = due,
                        Amount = remaining
                    });
                }
            }

            // 2. Lease contracts expiring within 30 days
            const string conSql = @"
SELECT c.ContractID, c.ApartmentID, a.ApartmentCode, c.EndDate, r.UserID, ISNULL(r.FullName, N'Cư dân'), ISNULL(r.Email, N'')
FROM dbo.Contracts c
INNER JOIN dbo.Apartments a ON a.ApartmentID = c.ApartmentID
LEFT JOIN dbo.Residents r ON r.ResidentID = c.ResidentID
WHERE c.Status IN (N'Active', N'ExpiringSoon', N'Đang hiệu lực')
  AND c.EndDate <= DATEADD(DAY, 30, CAST(GETDATE() AS DATE))
ORDER BY c.EndDate ASC;";

            using (var cmd = new SqlCommand(conSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int conId = reader.GetInt32(0);
                    int aptId = reader.GetInt32(1);
                    string aptCode = reader.GetString(2);
                    DateTime end = reader.GetDateTime(3);
                    int? userId = reader.IsDBNull(4) ? null : reader.GetInt32(4);
                    string resName = reader.GetString(5);
                    string resEmail = reader.GetString(6);

                    bool urgent = end.Date <= DateTime.Today.AddDays(7);
                    alerts.Add(new SystemAlertItem
                    {
                        Category = "Contracts",
                        Priority = urgent ? "Urgent" : "Upcoming",
                        Title = $"[Hợp đồng sắp hết hạn] Căn {aptCode} ({end:dd/MM/yyyy})",
                        Message = $"Hợp đồng #{conId} của {resName} ({aptCode}) sẽ hết hạn ngày {end:dd/MM/yyyy}.",
                        TargetPage = "residents",
                        TargetEntityId = conId,
                        ApartmentId = aptId,
                        ApartmentCode = aptCode,
                        RecipientUserId = userId,
                        RecipientName = resName,
                        RecipientEmail = resEmail,
                        DueDate = end
                    });
                }
            }

            // 3. MaintenanceSchedules due within 7 days or overdue/incomplete
            const string maintSql = @"
SELECT ms.MaintenanceID, a.AssetName, a.Location, ms.Category, ms.ScheduledDate, ms.Status
FROM dbo.MaintenanceSchedules ms
INNER JOIN dbo.Assets a ON a.AssetID = ms.AssetID
WHERE ms.Status NOT IN (N'Hoàn thành', N'Completed', N'Đã hủy', N'Cancelled')
  AND ms.ScheduledDate <= DATEADD(DAY, 7, CAST(GETDATE() AS DATE))
ORDER BY ms.ScheduledDate ASC;";

            using (var cmd = new SqlCommand(maintSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int mId = reader.GetInt32(0);
                    string assetName = reader.GetString(1);
                    string loc = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
                    string cat = reader.GetString(3);
                    DateTime sched = reader.GetDateTime(4);
                    string st = reader.GetString(5);

                    bool overdue = sched.Date < DateTime.Today;
                    alerts.Add(new SystemAlertItem
                    {
                        Category = "Maintenance",
                        Priority = overdue ? "Urgent" : "Upcoming",
                        Title = $"[Bảo trì {(overdue ? "QUÁ HẠN" : "SẮP TỚI")}] {assetName}",
                        Message = $"{cat} tại {loc} ({st}) — lịch {sched:dd/MM/yyyy}.",
                        TargetPage = "assets",
                        TargetEntityId = mId,
                        ApartmentCode = loc,
                        DueDate = sched
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error building system alerts");
        }

        return alerts;
    }
}
