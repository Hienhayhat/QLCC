using System;
using System.Collections.Generic;
using System.Linq;
using ApartmentManager.DTO;
using ApartmentManager.Utilities;
using Microsoft.Data.SqlClient;
using Serilog;

namespace ApartmentManager.DAL;

/// <summary>
/// Batch-loading DAL for the Visual Building & Apartment Matrix view (no N+1 queries).
/// </summary>
public static class BuildingMatrixDAL
{
    public static List<BuildingMatrixCardDTO> GetMatrixSnapshot(int? buildingId = null, int? onlyApartmentId = null)
    {
        var cards = new List<BuildingMatrixCardDTO>();

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            connection.Open();

            // 1. Apartments + Building/Block/Floor
            const string aptSql = @"
SELECT a.ApartmentID, a.ApartmentCode, b.BuildingID, b.BuildingName, bl.BlockName,
       f.FloorNumber, a.Area, ISNULL(a.ApartmentType, N''), ISNULL(a.Status, N'Empty')
FROM dbo.Apartments a
INNER JOIN dbo.Floors f ON f.FloorID = a.FloorID
INNER JOIN dbo.Blocks bl ON bl.BlockID = f.BlockID
INNER JOIN dbo.Buildings b ON b.BuildingID = bl.BuildingID
WHERE (@BuildingId IS NULL OR b.BuildingID = @BuildingId)
  AND (@OnlyApartmentId IS NULL OR a.ApartmentID = @OnlyApartmentId)
ORDER BY b.BuildingName, f.FloorNumber DESC, a.ApartmentCode;";

            var byId = new Dictionary<int, BuildingMatrixCardDTO>();
            using (var cmd = new SqlCommand(aptSql, connection))
            {
                cmd.Parameters.AddWithValue("@BuildingId", buildingId.HasValue && buildingId.Value > 0 ? buildingId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@OnlyApartmentId", onlyApartmentId.HasValue && onlyApartmentId.Value > 0 ? onlyApartmentId.Value : DBNull.Value);

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var dto = new BuildingMatrixCardDTO
                    {
                        ApartmentID = reader.GetInt32(0),
                        ApartmentCode = reader.GetString(1),
                        BuildingID = reader.GetInt32(2),
                        BuildingName = reader.GetString(3),
                        BlockName = reader.GetString(4),
                        FloorNumber = reader.GetInt32(5),
                        Area = reader.GetDecimal(6),
                        ApartmentType = reader.GetString(7),
                        Status = reader.GetString(8)
                    };
                    cards.Add(dto);
                    byId[dto.ApartmentID] = dto;
                }
            }

            if (cards.Count == 0)
            {
                return cards;
            }

            // 2. Active Residents (single batch query)
            const string resSql = @"
SELECT ApartmentID, FullName, ISNULL(Phone, N''), ISNULL(Email, N''), ISNULL(RelationshipWithOwner, N'')
FROM dbo.Residents
WHERE Status = N'Active' AND ApartmentID IS NOT NULL;";

            using (var cmd = new SqlCommand(resSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int aptId = reader.GetInt32(0);
                    if (!byId.TryGetValue(aptId, out var card)) continue;

                    card.HouseholdCount++;
                    string fullName = reader.GetString(1);
                    string phone = reader.GetString(2);
                    string email = reader.GetString(3);
                    string rel = reader.GetString(4);

                    bool isOwner = rel.Equals("Chủ hộ", StringComparison.OrdinalIgnoreCase) ||
                                   rel.Equals("Owner", StringComparison.OrdinalIgnoreCase);

                    if (string.IsNullOrWhiteSpace(card.PrimaryResidentName) || isOwner)
                    {
                        card.PrimaryResidentName = fullName;
                        card.PrimaryResidentPhone = phone;
                        card.PrimaryResidentEmail = email;
                    }
                }
            }

            // 3. Active Vehicles (single batch query)
            const string vehSql = @"
SELECT ApartmentID, ISNULL(VehicleType, N'Xe'), ISNULL(LicensePlate, N'')
FROM dbo.Vehicles
WHERE Status = N'Active' AND ApartmentID IS NOT NULL;";

            using (var cmd = new SqlCommand(vehSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int aptId = reader.GetInt32(0);
                    if (!byId.TryGetValue(aptId, out var card)) continue;
                    card.Vehicles.Add($"{reader.GetString(1)}: {reader.GetString(2)}");
                }
            }

            // 4. Active Lease Contracts (single batch query)
            const string conSql = @"
SELECT ApartmentID, StartDate, EndDate, ISNULL(Status, N'')
FROM dbo.Contracts
WHERE Status IN (N'Active', N'ExpiringSoon', N'Đang hiệu lực')
ORDER BY EndDate DESC;";

            using (var cmd = new SqlCommand(conSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int aptId = reader.GetInt32(0);
                    if (!byId.TryGetValue(aptId, out var card)) continue;
                    if (card.ContractEndDate.HasValue) continue;

                    DateTime start = reader.GetDateTime(1);
                    DateTime end = reader.GetDateTime(2);
                    card.ContractEndDate = end;
                    card.ContractSummary = $"{start:dd/MM/yyyy} → {end:dd/MM/yyyy} ({reader.GetString(3)})";
                }
            }

            // 5. Unpaid / Overdue Invoices (single batch query)
            const string invSql = @"
SELECT ApartmentID, TotalAmount, ISNULL(PaidAmount, 0), DueDate, ISNULL(PaymentStatus, N'Unpaid')
FROM dbo.Invoices
WHERE ISNULL(PaymentStatus, N'Unpaid') NOT IN (N'Paid', N'Cancelled', N'Đã thanh toán');";

            using (var cmd = new SqlCommand(invSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int aptId = reader.GetInt32(0);
                    if (!byId.TryGetValue(aptId, out var card)) continue;

                    decimal remaining = Math.Max(0, reader.GetDecimal(1) - reader.GetDecimal(2));
                    if (remaining <= 0) continue;

                    DateTime due = reader.GetDateTime(3);
                    string status = reader.GetString(4);
                    card.UnpaidInvoiceCount++;
                    card.TotalUnpaidDebt += remaining;
                    if (due.Date < DateTime.Today || status.Equals("Overdue", StringComparison.OrdinalIgnoreCase))
                    {
                        card.OverdueInvoiceCount++;
                    }
                }
            }

            // 6. Open Maintenance Complaints & MaintenanceSchedules linked to Building/Apartment
            const string compSql = @"
SELECT ApartmentID, Title, ISNULL(Category, N''), ISNULL(Status, N'New')
FROM dbo.Complaints
WHERE ApartmentID IS NOT NULL
  AND ISNULL(Status, N'New') NOT IN (N'Resolved', N'Closed', N'Đã xử lý', N'Đã đóng');";

            using (var cmd = new SqlCommand(compSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    int aptId = reader.GetInt32(0);
                    if (!byId.TryGetValue(aptId, out var card)) continue;

                    string title = reader.GetString(1);
                    string cat = reader.GetString(2);
                    string st = reader.GetString(3);
                    card.OpenMaintenanceCount++;
                    card.OpenMaintenanceItems.Add($"[{st}] {title} ({cat})");
                }
            }

            // Also check MaintenanceSchedules whose Asset.Location mentions ApartmentCode
            const string maintSql = @"
SELECT ms.Category, ms.ScheduledDate, ms.Status, a.Location, a.AssetName
FROM dbo.MaintenanceSchedules ms
INNER JOIN dbo.Assets a ON a.AssetID = ms.AssetID
WHERE ms.Status NOT IN (N'Hoàn thành', N'Completed', N'Đã hủy', N'Cancelled');";

            using (var cmd = new SqlCommand(maintSql, connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    string cat = reader.GetString(0);
                    DateTime sched = reader.GetDateTime(1);
                    string st = reader.GetString(2);
                    string loc = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
                    string assetName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);

                    foreach (var card in cards)
                    {
                        if (!string.IsNullOrWhiteSpace(loc) &&
                            loc.Contains(card.ApartmentCode, StringComparison.OrdinalIgnoreCase))
                        {
                            card.OpenMaintenanceCount++;
                            card.OpenMaintenanceItems.Add($"[Bảo trì {sched:dd/MM}] {assetName}: {cat} ({st})");
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error loading BuildingMatrix snapshot");
        }

        return cards;
    }
}
