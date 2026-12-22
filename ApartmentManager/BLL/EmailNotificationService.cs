using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using ApartmentManager.DAL;
using ApartmentManager.Utilities;
using Microsoft.Data.SqlClient;
using Serilog;

namespace ApartmentManager.BLL;

public class SmtpSettingsModel
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = "no-reply@apartmentmanager.local";
    public string FromName { get; set; } = "Ban Quản Lý Chung Cư";
}

/// <summary>
/// Async SMTP email notification service with HTML templates and safe feature-flag guard.
/// </summary>
public static class EmailNotificationService
{
    public static SmtpSettingsModel GetSettings()
    {
        static string ReadStr(string key, string fallback)
        {
            string val = ConfigurationHelper.GetAppSetting(key);
            return string.IsNullOrWhiteSpace(val) ? fallback : val;
        }

        var model = new SmtpSettingsModel
        {
            Enabled = ConfigurationHelper.GetAppSettingAsBool("EnableEmailNotification", false),
            Host = ReadStr("SmtpHost", "smtp.gmail.com"),
            Port = ConfigurationHelper.GetAppSettingAsInt("SmtpPort", 587),
            EnableSsl = ConfigurationHelper.GetAppSettingAsBool("SmtpEnableSsl", true),
            Username = ReadStr("SmtpUsername", ""),
            Password = ReadStr("SmtpPassword", ""),
            FromEmail = ReadStr("SmtpFromEmail", "no-reply@apartmentmanager.local"),
            FromName = ReadStr("SmtpFromName", "Ban Quản Lý Chung Cư")
        };

        // Allow DB SystemConfig overrides saved by Admin in Settings UI
        try
        {
            using var conn = DatabaseHelper.CreateConnection();
            using var cmd = new SqlCommand(
                "SELECT ConfigKey, ConfigValue FROM dbo.SystemConfig WHERE ConfigKey LIKE 'Smtp%' OR ConfigKey = 'EnableEmailNotification'", conn);
            conn.Open();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string key = reader.GetString(0);
                string val = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                if (string.IsNullOrWhiteSpace(val)) continue;

                switch (key)
                {
                    case "EnableEmailNotification":
                        if (bool.TryParse(val, out bool en)) model.Enabled = en;
                        break;
                    case "SmtpHost": model.Host = val; break;
                    case "SmtpPort":
                        if (int.TryParse(val, out int port) && port > 0) model.Port = port;
                        break;
                    case "SmtpEnableSsl":
                        if (bool.TryParse(val, out bool ssl)) model.EnableSsl = ssl;
                        break;
                    case "SmtpUsername": model.Username = val; break;
                    case "SmtpPassword": model.Password = val; break;
                    case "SmtpFromEmail": model.FromEmail = val; break;
                    case "SmtpFromName": model.FromName = val; break;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Could not load SMTP overrides from SystemConfig; using app.config defaults.");
        }

        return model;
    }

    public static string BuildPaymentReminderHtml(string residentName, string apartmentCode, decimal amount, DateTime dueDate, bool isOverdue)
    {
        string badgeColor = isOverdue ? "#DC2626" : "#D97706";
        string statusText = isOverdue ? "ĐÃ QUÁ HẠN THANH TOÁN" : "SẮP ĐẾN HẠN THANH TOÁN";

        return $@"
<!DOCTYPE html>
<html>
<body style='font-family:Segoe UI,Arial,sans-serif;background:#f4f7fb;padding:24px;color:#1e293b;'>
  <div style='max-width:580px;margin:auto;background:#ffffff;border-radius:12px;border:1px solid #dbe4f0;overflow:hidden;'>
    <div style='background:#003068;color:#ffffff;padding:20px 24px;'>
      <h2 style='margin:0;font-size:18px;'>THÔNG BÁO NHẮC PHÍ DỊCH VỤ CHUNG CƯ</h2>
    </div>
    <div style='padding:24px;'>
      <span style='display:inline-block;padding:4px 10px;border-radius:6px;background:{badgeColor};color:#fff;font-size:12px;font-weight:bold;'>{statusText}</span>
      <p style='margin-top:16px;'>Kính gửi Quý cư dân <strong>{WebUtility.HtmlEncode(residentName)}</strong> (Căn hộ <strong>{WebUtility.HtmlEncode(apartmentCode)}</strong>),</p>
      <p>Ban Quản Lý xin thông báo hóa đơn phí dịch vụ của căn hộ đang có số dư cần thanh toán:</p>
      <table style='width:100%;border-collapse:collapse;margin:16px 0;background:#f8fafc;border-radius:8px;'>
        <tr><td style='padding:10px 14px;color:#64748b;'>Căn hộ</td><td style='padding:10px 14px;font-weight:bold;'>{WebUtility.HtmlEncode(apartmentCode)}</td></tr>
        <tr><td style='padding:10px 14px;color:#64748b;'>Số tiền cần thanh toán</td><td style='padding:10px 14px;font-weight:bold;color:#dc2626;'>{amount:N0} VNĐ</td></tr>
        <tr><td style='padding:10px 14px;color:#64748b;'>Hạn thanh toán</td><td style='padding:10px 14px;font-weight:bold;'>{dueDate:dd/MM/yyyy}</td></tr>
      </table>
      <p>Quý cư dân vui lòng thanh toán qua mục <strong>Hóa đơn của tôi (VietQR)</strong> trên ứng dụng hoặc tại văn phòng Ban Quản Lý.</p>
      <p style='color:#64748b;font-size:12px;margin-top:24px;'>Trân trọng,<br/>Ban Quản Lý Khu Chung Cư</p>
    </div>
  </div>
</body>
</html>";
    }

    public static string BuildContractRenewalHtml(string residentName, string apartmentCode, DateTime endDate)
    {
        return $@"
<!DOCTYPE html>
<html>
<body style='font-family:Segoe UI,Arial,sans-serif;background:#f4f7fb;padding:24px;color:#1e293b;'>
  <div style='max-width:580px;margin:auto;background:#ffffff;border-radius:12px;border:1px solid #dbe4f0;overflow:hidden;'>
    <div style='background:#003068;color:#ffffff;padding:20px 24px;'>
      <h2 style='margin:0;font-size:18px;'>THÔNG BÁO GIA HẠN HỢP ĐỒNG CĂN HỘ</h2>
    </div>
    <div style='padding:24px;'>
      <p>Kính gửi Quý cư dân <strong>{WebUtility.HtmlEncode(residentName)}</strong>,</p>
      <p>Hợp đồng thuê/sử dụng căn hộ <strong>{WebUtility.HtmlEncode(apartmentCode)}</strong> của Quý vị sẽ hết hạn vào ngày <strong>{endDate:dd/MM/yyyy}</strong>.</p>
      <p>Vui lòng liên hệ Ban Quản Lý trước ngày hết hạn để làm thủ tục gia hạn hoặc bàn giao căn hộ theo quy định.</p>
      <p style='color:#64748b;font-size:12px;margin-top:24px;'>Trân trọng,<br/>Ban Quản Lý Khu Chung Cư</p>
    </div>
  </div>
</body>
</html>";
    }

    public static async Task<(bool Success, string Message)> SendEmailAsync(string toEmail, string subject, string htmlBody, int? executedByUserId = null)
    {
        var settings = GetSettings();
        if (!settings.Enabled)
        {
            Log.Warning("Email sending skipped because EnableEmailNotification is false. Target={Email}, Subject={Subject}", toEmail, subject);
            return (false, "Gửi Email đang tắt (EnableEmailNotification = false). Bật trong Cấu hình hệ thống hoặc app.config để gửi thật.");
        }

        if (string.IsNullOrWhiteSpace(toEmail) || !ValidationHelper.IsValidEmail(toEmail))
        {
            return (false, $"Email người nhận không hợp lệ: '{toEmail}'.");
        }

        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            return (false, "Chưa cấu hình máy chủ SMTP (SmtpHost).");
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(settings.FromEmail, settings.FromName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };
            message.To.Add(toEmail.Trim());

            using var client = new SmtpClient(settings.Host, settings.Port)
            {
                EnableSsl = settings.EnableSsl,
                Timeout = 12000
            };

            if (!string.IsNullOrWhiteSpace(settings.Username))
            {
                client.Credentials = new NetworkCredential(settings.Username, settings.Password);
            }

            await client.SendMailAsync(message).ConfigureAwait(false);
            AuditLogDAL.LogAction(executedByUserId, "SendReminderEmail", "Notifications", description: $"Gửi email tới {toEmail}: {subject}");
            Log.Information("Reminder email sent to {Email}: {Subject}", toEmail, subject);
            return (true, $"Đã gửi email thành công tới {toEmail}.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "SMTP send failed for {Email}", toEmail);
            return (false, $"Gửi email thất bại ({toEmail}): {ex.Message}");
        }
    }

    public static async Task<(int SentCount, int FailedCount, string Summary)> SendBulkAlertEmailsAsync(
        IEnumerable<SystemAlertItem> alerts,
        int? executedByUserId)
    {
        var settings = GetSettings();
        if (!settings.Enabled)
        {
            Log.Warning("Bulk email reminder skipped: EnableEmailNotification is false.");
            return (0, 0, "Gửi Email đang tắt (EnableEmailNotification = false). Vui lòng bật trong Cấu hình hệ thống / app.config.");
        }

        int sent = 0;
        int failed = 0;

        foreach (var alert in alerts)
        {
            if (string.IsNullOrWhiteSpace(alert.RecipientEmail))
            {
                continue;
            }

            string subject;
            string html;
            if (alert.Category == "Contracts")
            {
                subject = $"[QLCC] Thông báo gia hạn hợp đồng căn hộ {alert.ApartmentCode}";
                html = BuildContractRenewalHtml(alert.RecipientName, alert.ApartmentCode, alert.DueDate ?? DateTime.Today);
            }
            else
            {
                subject = $"[QLCC] Nhắc thanh toán phí dịch vụ căn hộ {alert.ApartmentCode}";
                html = BuildPaymentReminderHtml(alert.RecipientName, alert.ApartmentCode, alert.Amount, alert.DueDate ?? DateTime.Today, alert.Priority == "Urgent");
            }

            var res = await SendEmailAsync(alert.RecipientEmail, subject, html, executedByUserId).ConfigureAwait(false);
            if (res.Success) sent++; else failed++;
        }

        return (sent, failed, $"Kết quả gửi hàng loạt: Thành công {sent}, Thất bại {failed}.");
    }
}
