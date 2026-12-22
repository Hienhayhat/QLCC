using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ApartmentManager.DAL;
using ApartmentManager.DTO;
using ApartmentManager.Utilities;
using Microsoft.Data.SqlClient;
using Serilog;

namespace ApartmentManager.BLL;

public class AiSettingsModel
{
    public bool Enabled { get; set; }
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-3.5-flash-lite";
}

public class MeterOcrResult
{
    public bool Success { get; set; }
    public decimal? Reading { get; set; }
    public string Confidence { get; set; } = "unknown";
    public string Notes { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
}

public class UtilityAnomalyItem
{
    public int ApartmentId { get; set; }
    public string ApartmentCode { get; set; } = string.Empty;
    public string ResidentName { get; set; } = string.Empty;
    public decimal PreviousAvgConsumption { get; set; }
    public decimal CurrentConsumption { get; set; }
    public decimal PercentIncrease { get; set; }
}

/// <summary>
/// Shared, lightweight, fault-tolerant Gemini REST API client with strict RBAC context isolation.
/// </summary>
public static class AiAssistantService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(35)
    };

    public static AiSettingsModel GetSettings()
    {
        static string ReadStr(string key, string fallback)
        {
            string val = ConfigurationHelper.GetAppSetting(key);
            return string.IsNullOrWhiteSpace(val) ? fallback : val.Trim();
        }

        var settings = new AiSettingsModel
        {
            Enabled = ConfigurationHelper.GetAppSettingAsBool("EnableAiFeatures", false),
            ApiKey = ReadStr("GeminiApiKey", ""),
            Model = ReadStr("GeminiModel", "gemini-3.5-flash-lite")
        };

        // Allow runtime overrides from SystemConfig saved by Admin in Settings UI
        try
        {
            using var conn = DatabaseHelper.CreateConnection();
            using var cmd = new SqlCommand(
                "SELECT ConfigKey, ConfigValue FROM dbo.SystemConfig WHERE ConfigKey IN ('EnableAiFeatures', 'GeminiApiKey', 'GeminiModel')", conn);
            conn.Open();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string key = reader.GetString(0);
                string val = reader.IsDBNull(1) ? string.Empty : reader.GetString(1).Trim();
                if (string.IsNullOrWhiteSpace(val)) continue;

                switch (key)
                {
                    case "EnableAiFeatures":
                        if (bool.TryParse(val, out bool en)) settings.Enabled = en;
                        break;
                    case "GeminiApiKey":
                        settings.ApiKey = val;
                        break;
                    case "GeminiModel":
                        settings.Model = val;
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Could not load AI config overrides from SystemConfig; using app.config.");
        }

        return settings;
    }

    public static (bool IsReady, string Message) CheckAvailability()
    {
        var settings = GetSettings();
        if (!settings.Enabled)
        {
            return (false, "Tính năng AI hiện đang tắt (EnableAiFeatures = false). Vui lòng bật trong Cấu hình hệ thống hoặc app.config.");
        }

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return (false, "Chưa cấu hình GeminiApiKey. Vui lòng nhập API key trong Cấu hình hệ thống (Admin) hoặc app.config.");
        }

        return (true, string.Empty);
    }

    /// <summary>
    /// Calls Gemini REST API for text generation asynchronously.
    /// </summary>
    public static async Task<(bool Success, string Text, string Error)> GenerateTextAsync(
        string systemPrompt,
        string userPrompt,
        bool expectJson = false)
    {
        var (ready, msg) = CheckAvailability();
        if (!ready)
        {
            Log.Warning("AI GenerateTextAsync skipped: {Reason}", msg);
            return (false, string.Empty, msg);
        }

        var settings = GetSettings();
        string model = string.IsNullOrWhiteSpace(settings.Model) ? "gemini-3.5-flash-lite" : settings.Model;

        var payload = new Dictionary<string, object>
        {
            ["systemInstruction"] = new
            {
                parts = new[] { new { text = systemPrompt ?? string.Empty } }
            },
            ["contents"] = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt ?? string.Empty } }
                }
            },
            ["generationConfig"] = expectJson
                ? (object)new { temperature = 0.2, responseMimeType = "application/json" }
                : new { temperature = 0.4 }
        };

        return await SendGeminiRequestAsync(model, settings.ApiKey, payload).ConfigureAwait(false);
    }

    /// <summary>
    /// Calls Gemini REST API with inline base64 image for meter reading OCR asynchronously.
    /// </summary>
    public static async Task<(bool Success, string Text, string Error)> AnalyzeImageAsync(
        string prompt,
        byte[] imageBytes,
        string mimeType,
        bool expectJson = true)
    {
        var (ready, msg) = CheckAvailability();
        if (!ready)
        {
            Log.Warning("AI AnalyzeImageAsync skipped: {Reason}", msg);
            return (false, string.Empty, msg);
        }

        if (imageBytes == null || imageBytes.Length == 0)
        {
            return (false, string.Empty, "Ảnh tải lên rỗng hoặc không hợp lệ.");
        }

        var settings = GetSettings();
        string model = string.IsNullOrWhiteSpace(settings.Model) ? "gemini-3.5-flash-lite" : settings.Model;
        string safeMime = string.IsNullOrWhiteSpace(mimeType) ? "image/jpeg" : mimeType;

        var payload = new Dictionary<string, object>
        {
            ["contents"] = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = prompt },
                        new
                        {
                            inlineData = new
                            {
                                mimeType = safeMime,
                                data = Convert.ToBase64String(imageBytes)
                            }
                        }
                    }
                }
            },
            ["generationConfig"] = expectJson
                ? (object)new { temperature = 0.1, responseMimeType = "application/json" }
                : new { temperature = 0.2 }
        };

        return await SendGeminiRequestAsync(model, settings.ApiKey, payload).ConfigureAwait(false);
    }

    private static async Task<(bool Success, string Text, string Error)> SendGeminiRequestAsync(
        string model,
        string apiKey,
        object payload)
    {
        const string fallbackModel = "gemini-3.5-flash-lite";
        var primary = await SendToModelEndpointsAsync(model, apiKey, payload).ConfigureAwait(false);
        if (primary.Success)
        {
            return (true, primary.Text, string.Empty);
        }

        if (primary.StatusCode == 404 && !string.Equals(model, fallbackModel, StringComparison.OrdinalIgnoreCase))
        {
            Log.Warning("Model {Model} returned 404; retrying with {FallbackModel}", model, fallbackModel);
            var retried = await SendToModelEndpointsAsync(fallbackModel, apiKey, payload).ConfigureAwait(false);
            return (retried.Success, retried.Text, retried.Error);
        }

        return (false, string.Empty, primary.Error);
    }

    private static async Task<(bool Success, int StatusCode, string Text, string Error)> SendToModelEndpointsAsync(
        string model,
        string apiKey,
        object payload)
    {
        bool isVertexExpressKey = apiKey.StartsWith("AQ.", StringComparison.OrdinalIgnoreCase);
        string safeModel = Uri.EscapeDataString(model);
        string primaryUrl = isVertexExpressKey
            ? $"https://aiplatform.googleapis.com/v1/publishers/google/models/{safeModel}:generateContent?key={Uri.EscapeDataString(apiKey)}"
            : $"https://generativelanguage.googleapis.com/v1beta/models/{safeModel}:generateContent";
        string fallbackUrl = isVertexExpressKey
            ? $"https://generativelanguage.googleapis.com/v1beta/models/{safeModel}:generateContent"
            : $"https://aiplatform.googleapis.com/v1/publishers/google/models/{safeModel}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        var first = await PostToEndpointAsync(primaryUrl, isVertexExpressKey ? null : apiKey, payload).ConfigureAwait(false);
        if (first.Success || first.StatusCode is not (400 or 401 or 403 or 404))
        {
            return first;
        }

        Log.Warning("Primary Gemini endpoint failed ({StatusCode}), trying alternate endpoint.", first.StatusCode);
        return await PostToEndpointAsync(fallbackUrl, isVertexExpressKey ? apiKey : null, payload).ConfigureAwait(false);
    }

    private static async Task<(bool Success, int StatusCode, string Text, string Error)> PostToEndpointAsync(
        string endpoint,
        string? headerApiKey,
        object payload)
    {
        try
        {
            string json = JsonSerializer.Serialize(payload);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            if (!string.IsNullOrWhiteSpace(headerApiKey))
            {
                request.Headers.Add("x-goog-api-key", headerApiKey);
            }
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            using var response = await Http.SendAsync(request).ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                string apiError = ExtractGeminiError(body);
                Log.Warning("Gemini API returned HTTP {StatusCode}: {Error}", (int)response.StatusCode, apiError);
                return (false, (int)response.StatusCode, string.Empty, $"Gemini API lỗi ({(int)response.StatusCode}): {apiError}");
            }

            string text = ExtractGeminiText(body);
            if (string.IsNullOrWhiteSpace(text))
            {
                return (false, (int)response.StatusCode, string.Empty, "Gemini không trả về nội dung văn bản nào.");
            }

            return (true, (int)response.StatusCode, text.Trim(), string.Empty);
        }
        catch (TaskCanceledException)
        {
            return (false, 0, string.Empty, "Kết nối tới Gemini API bị quá thời gian (timeout). Vui lòng thử lại.");
        }
        catch (HttpRequestException ex)
        {
            Log.Warning(ex, "Network error calling Gemini API");
            return (false, 0, string.Empty, $"Không thể kết nối Internet tới Gemini API: {ex.Message}");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unexpected error calling Gemini API");
            return (false, 0, string.Empty, $"Lỗi gọi dịch vụ AI: {ex.Message}");
        }
    }

    private static string ExtractGeminiText(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            return string.Empty;
        }

        var first = candidates[0];
        if (!first.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts))
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
            {
                sb.Append(textProp.GetString());
            }
        }
        return sb.ToString();
    }

    private static string ExtractGeminiError(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg))
            {
                return msg.GetString() ?? "Unknown API error";
            }
        }
        catch { }

        return json.Length > 200 ? json[..200] : json;
    }

    private static string StripCodeFences(string raw)
    {
        string trimmed = (raw ?? string.Empty).Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            int firstNewline = trimmed.IndexOf('\n');
            if (firstNewline >= 0)
            {
                trimmed = trimmed[(firstNewline + 1)..];
            }
            if (trimmed.EndsWith("```", StringComparison.Ordinal))
            {
                trimmed = trimmed[..^3];
            }
        }
        return trimmed.Trim();
    }

    /// <summary>
    /// Workflow A1: Extracts numeric meter reading from an electricity/water meter photo as clean JSON.
    /// </summary>
    public static async Task<MeterOcrResult> ParseMeterReadingFromImageAsync(
        byte[] imageBytes,
        string mimeType,
        string serviceType,
        decimal oldIndex)
    {
        string svcVi = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase) ? "đồng hồ nước (m3)" : "công tơ điện (kWh)";
        string prompt =
            $"Hãy đọc chính xác chỉ số trên ảnh {svcVi}. Chỉ số tháng trước là {oldIndex:0.##}. " +
            "Bỏ qua phần chữ số thập phân màu đỏ nhỏ nếu đó là đồng hồ nước cơ học thông thường, chỉ lấy chỉ số chính. " +
            "Trả về DUY NHẤT một JSON hợp lệ đúng định dạng sau, không kèm giải thích ngoài JSON: " +
            "{\"reading\": <số hoặc null nếu không đọc được>, \"confidence\": \"high|medium|low\", \"notes\": \"<ghi chú ngắn tiếng Việt>\"}";

        var response = await AnalyzeImageAsync(prompt, imageBytes, mimeType, expectJson: true).ConfigureAwait(false);
        if (!response.Success)
        {
            return new MeterOcrResult { Success = false, ErrorMessage = response.Error };
        }

        try
        {
            string cleaned = StripCodeFences(response.Text);
            using var doc = JsonDocument.Parse(cleaned);
            var root = doc.RootElement;

            decimal? reading = null;
            if (root.TryGetProperty("reading", out var rProp))
            {
                if (rProp.ValueKind == JsonValueKind.Number && rProp.TryGetDecimal(out decimal decVal))
                {
                    reading = decVal;
                }
                else if (rProp.ValueKind == JsonValueKind.String &&
                         decimal.TryParse(rProp.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal strVal))
                {
                    reading = strVal;
                }
            }

            string confidence = root.TryGetProperty("confidence", out var cProp) ? (cProp.GetString() ?? "medium") : "medium";
            string notes = root.TryGetProperty("notes", out var nProp) ? (nProp.GetString() ?? string.Empty) : string.Empty;

            if (!reading.HasValue)
            {
                return new MeterOcrResult
                {
                    Success = false,
                    Confidence = confidence,
                    Notes = notes,
                    ErrorMessage = string.IsNullOrWhiteSpace(notes) ? "AI không đọc được chỉ số rõ ràng từ ảnh." : notes
                };
            }

            return new MeterOcrResult
            {
                Success = true,
                Reading = reading.Value,
                Confidence = confidence,
                Notes = notes
            };
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed parsing Gemini OCR JSON: {Raw}", response.Text);
            return new MeterOcrResult
            {
                Success = false,
                ErrorMessage = $"AI trả về định dạng không đọc được: {response.Text}"
            };
        }
    }

    /// <summary>
    /// Workflow A2: Detects consumption spikes >35% vs previous months and asks Gemini for concise anomaly insights.
    /// </summary>
    public static async Task<(bool Success, List<UtilityAnomalyItem> Anomalies, string AiSummary, string Error)> AnalyzeUtilityAnomaliesAsync(
        int month,
        int year,
        string serviceType,
        List<UtilityReadingDTO> currentRows,
        Dictionary<int, decimal> previousAvgMap)
    {
        var anomalies = new List<UtilityAnomalyItem>();
        foreach (var row in currentRows)
        {
            if (row.Consumption <= 0) continue;
            if (!previousAvgMap.TryGetValue(row.ApartmentId, out decimal prevAvg) || prevAvg <= 0) continue;

            decimal pctIncrease = Math.Round((row.Consumption - prevAvg) / prevAvg * 100m, 1);
            if (pctIncrease > 35m)
            {
                anomalies.Add(new UtilityAnomalyItem
                {
                    ApartmentId = row.ApartmentId,
                    ApartmentCode = row.ApartmentCode,
                    ResidentName = row.ResidentName,
                    PreviousAvgConsumption = prevAvg,
                    CurrentConsumption = row.Consumption,
                    PercentIncrease = pctIncrease
                });
            }
        }

        anomalies = anomalies.OrderByDescending(a => a.PercentIncrease).ToList();

        var (ready, msg) = CheckAvailability();
        if (!ready)
        {
            return (false, anomalies, string.Empty, msg);
        }

        if (anomalies.Count == 0)
        {
            return (true, anomalies, "Không phát hiện căn hộ nào có mức tiêu thụ tăng bất thường (>35%) so với trung bình các tháng trước.", string.Empty);
        }

        string svcVi = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase) ? "Nước (m3)" : "Điện (kWh)";
        var sb = new StringBuilder();
        sb.AppendLine($"Kỳ T{month:00}/{year} - Dịch vụ: {svcVi}. Các căn hộ tăng >35% so với TB các tháng trước:");
        foreach (var a in anomalies.Take(20))
        {
            sb.AppendLine($"- Căn {a.ApartmentCode} ({a.ResidentName}): TB trước {a.PreviousAvgConsumption:N1} -> Kỳ này {a.CurrentConsumption:N1} (+{a.PercentIncrease:N1}%)");
        }

        string sysPrompt =
            "Bạn là chuyên gia vận hành tòa nhà chung cư. Hãy tóm tắt ngắn gọn bằng tiếng Việt (tối đa 5 gạch đầu dòng): " +
            "căn hộ nào cần kiểm tra ưu tiên nhất, nguyên nhân có thể (rò rỉ nước, nhập sai chỉ số, thiết bị hỏng) và hành động khuyến nghị cho Ban Quản Lý.";

        var aiRes = await GenerateTextAsync(sysPrompt, sb.ToString(), expectJson: false).ConfigureAwait(false);
        return (aiRes.Success, anomalies, aiRes.Text, aiRes.Error);
    }

    /// <summary>
    /// Workflow B: Generates a polite, context-aware HTML reminder email (friendly for upcoming, firmer for overdue).
    /// </summary>
    public static async Task<(bool Success, string Subject, string HtmlBody, string Error)> DraftReminderEmailHtmlAsync(SystemAlertItem alert)
    {
        bool isOverdue = string.Equals(alert.Priority, "Urgent", StringComparison.OrdinalIgnoreCase);
        string tone = isOverdue
            ? "nghiêm túc, lịch sự nhưng dứt khoát (nhấn mạnh đã quá hạn và đề nghị thanh toán sớm để tránh ảnh hưởng dịch vụ)"
            : "thân thiện, nhẹ nhàng, nhắc trước hạn thanh toán";

        string categoryDesc = alert.Category == "Contracts" ? "gia hạn hợp đồng căn hộ" : "thanh toán hóa đơn phí dịch vụ";

        string sysPrompt =
            "Bạn là trợ lý Ban Quản Lý chung cư chuyên nghiệp. Soạn email nhắc cư dân bằng tiếng Việt. " +
            "Trả về DUY NHẤT JSON hợp lệ theo mẫu: {\"subject\": \"<tiêu đề>\", \"htmlBody\": \"<nội dung HTML hoàn chỉnh, dùng inline CSS đơn giản, sạch đẹp>\"}.";

        string userPrompt =
            $"Hãy soạn email {categoryDesc} với giọng văn {tone}.\n" +
            $"- Cư dân: {alert.RecipientName}\n" +
            $"- Căn hộ: {alert.ApartmentCode}\n" +
            $"- Số dư còn phải thanh toán: {alert.Amount:N0} VNĐ\n" +
            $"- Hạn/Ngày hết hạn: {(alert.DueDate.HasValue ? alert.DueDate.Value.ToString("dd/MM/yyyy") : "Sắp tới")}\n" +
            $"- Trạng thái: {(isOverdue ? "Quá hạn / Khẩn" : "Sắp đến hạn")}\n" +
            $"- Chi tiết: {alert.Message}";

        var aiRes = await GenerateTextAsync(sysPrompt, userPrompt, expectJson: true).ConfigureAwait(false);
        if (!aiRes.Success)
        {
            return (false, string.Empty, string.Empty, aiRes.Error);
        }

        try
        {
            string cleaned = StripCodeFences(aiRes.Text);
            using var doc = JsonDocument.Parse(cleaned);
            string subject = doc.RootElement.TryGetProperty("subject", out var sProp) ? (sProp.GetString() ?? string.Empty) : string.Empty;
            string htmlBody = doc.RootElement.TryGetProperty("htmlBody", out var bProp) ? (bProp.GetString() ?? string.Empty) : string.Empty;

            if (string.IsNullOrWhiteSpace(htmlBody))
            {
                return (false, string.Empty, string.Empty, "AI không tạo được nội dung HTML email.");
            }

            return (true, subject, htmlBody, string.Empty);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed parsing AI drafted email JSON; returning raw text wrapped in HTML.");
            string fallbackSubject = alert.Category == "Contracts"
                ? $"[QLCC] Thông báo gia hạn hợp đồng căn hộ {alert.ApartmentCode}"
                : $"[QLCC] Nhắc thanh toán phí dịch vụ căn hộ {alert.ApartmentCode}";
            string wrapped = $"<div style='font-family:Segoe UI,Arial,sans-serif;line-height:1.6;'>{Regex.Replace(System.Net.WebUtility.HtmlEncode(aiRes.Text), @"\r?\n", "<br/>")}</div>";
            return (true, fallbackSubject, wrapped, string.Empty);
        }
    }

    /// <summary>
    /// Workflow C: Strictly builds RBAC-scoped context data for the logged-in user before calling Gemini.
    /// </summary>
    public static (string RoleScopeLabel, string ContextData) BuildRoleScopedContext(UserSession? session)
    {
        if (session == null)
        {
            return ("Chưa đăng nhập", "Không có dữ liệu phiên làm việc.");
        }

        string role = (session.RoleName ?? string.Empty).Trim();
        bool isResident = role.Equals("Resident", StringComparison.OrdinalIgnoreCase) ||
                          role.Equals("Cư dân", StringComparison.OrdinalIgnoreCase);
        bool isMaintenance = role.Equals("Kỹ thuật", StringComparison.OrdinalIgnoreCase) ||
                             role.Equals("Technician", StringComparison.OrdinalIgnoreCase) ||
                             role.Equals("Maintenance", StringComparison.OrdinalIgnoreCase);

        var sb = new StringBuilder();
        sb.AppendLine($"Người dùng hiện tại: {session.FullName} (Vai trò: {role}) | Ngày hôm nay: {DateTime.Today:dd/MM/yyyy}");

        if (isResident)
        {
            var resident = ResidentDAL.GetResidentByUserID(session.UserID);
            if (resident == null || resident.ApartmentID <= 0)
            {
                return ("Phạm vi: Cư dân (Căn hộ của tôi)", sb.ToString() + "\nTài khoản chưa liên kết với căn hộ nào.");
            }

            var apt = ApartmentDAL.GetApartmentByID(resident.ApartmentID);
            sb.AppendLine($"Căn hộ của cư dân: {apt?.ApartmentCode ?? resident.ApartmentCode} (Tầng {apt?.FloorNumber}, {apt?.Area} m²)");

            var utilities = UtilityReadingDAL.GetReadingsByApartment(resident.ApartmentID).Take(12).ToList();
            sb.AppendLine($"--- Lịch sử Điện/Nước gần nhất ({utilities.Count} bản ghi) ---");
            foreach (var u in utilities)
            {
                sb.AppendLine($"• T{u.Month:00}/{u.Year} {u.ServiceType}: Cũ {u.OldIndex:N1} -> Mới {u.NewIndex:N1}, Tiêu thụ {u.Consumption:N1}, Thành tiền {u.TotalAmount:N0} VNĐ ({(u.IsBilled ? "Đã xuất HĐ" : "Chưa xuất HĐ")})");
            }

            var myInvoices = InvoiceDAL.GetAllInvoices()
                .Where(i => i.ApartmentID == resident.ApartmentID)
                .OrderByDescending(i => i.Year).ThenByDescending(i => i.Month)
                .Take(10)
                .ToList();
            sb.AppendLine($"--- Hóa đơn của căn hộ ({myInvoices.Count} gần nhất) ---");
            foreach (var inv in myInvoices)
            {
                decimal rem = Math.Max(0, inv.TotalAmount - inv.PaidAmount);
                sb.AppendLine($"• HĐ #{inv.InvoiceID} T{inv.Month:00}/{inv.Year}: Tổng {inv.TotalAmount:N0}đ, Đã đóng {inv.PaidAmount:N0}đ, Còn nợ {rem:N0}đ, Hạn {inv.DueDate:dd/MM/yyyy}, TT: {inv.PaymentStatus}");
            }

            var myContracts = ContractDAL.GetContractsByApartment(resident.ApartmentID);
            sb.AppendLine($"--- Hợp đồng căn hộ ({myContracts.Count}) ---");
            foreach (var c in myContracts)
            {
                sb.AppendLine($"• HĐ #{c.ContractID}: {((DateTime)c.StartDate):dd/MM/yyyy} -> {((DateTime)c.EndDate):dd/MM/yyyy} ({c.Status})");
            }

            return ("Phạm vi: Cư dân (Chỉ căn hộ của tôi)", sb.ToString());
        }

        if (isMaintenance)
        {
            var schedules = AssetDAL.GetMaintenanceSchedules()
                .Where(m => !m.Status.Equals("Hoàn thành", StringComparison.OrdinalIgnoreCase) &&
                            !m.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) &&
                            !m.Status.Equals("Đã hủy", StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.ScheduledDate)
                .Take(30)
                .ToList();

            sb.AppendLine($"--- Lịch bảo trì đang mở ({schedules.Count}) ---");
            foreach (var m in schedules)
            {
                sb.AppendLine($"• #{m.MaintenanceID} {m.AssetName} ({m.Location}): {m.Category}, Lịch {m.ScheduledDate:dd/MM/yyyy}, TT: {m.Status}, Phụ trách: {m.AssignedTo}");
            }

            return ("Phạm vi: Kỹ thuật (Chỉ lịch bảo trì)", sb.ToString());
        }

        // Admin / Manager / Accountant scope
        var alerts = NotificationScannerService.GetRoleScopedAlerts(session);
        var invAlerts = alerts.Where(a => a.Category == "Invoices").ToList();
        var conAlerts = alerts.Where(a => a.Category == "Contracts").ToList();
        var mntAlerts = alerts.Where(a => a.Category == "Maintenance").ToList();

        sb.AppendLine($"--- Tóm tắt Cảnh báo toàn tòa nhà ---");
        sb.AppendLine($"• Hóa đơn sắp/quá hạn: {invAlerts.Count} (Tổng dư nợ cảnh báo: {invAlerts.Sum(a => a.Amount):N0} VNĐ)");
        foreach (var a in invAlerts.Take(10))
        {
            sb.AppendLine($"  - {a.Title}: {a.Message}");
        }

        sb.AppendLine($"• Hợp đồng sắp hết hạn (30 ngày): {conAlerts.Count}");
        foreach (var a in conAlerts.Take(10))
        {
            sb.AppendLine($"  - {a.Title}: {a.Message}");
        }

        sb.AppendLine($"• Lịch bảo trì sắp tới / quá hạn: {mntAlerts.Count}");
        foreach (var a in mntAlerts.Take(10))
        {
            sb.AppendLine($"  - {a.Title}: {a.Message}");
        }

        return ($"Phạm vi: Quản trị / Vận hành ({role})", sb.ToString());
    }

    public static async Task<(bool Success, string Reply, string Error)> AskAssistantAsync(UserSession? session, string userQuestion)
    {
        if (string.IsNullOrWhiteSpace(userQuestion))
        {
            return (false, string.Empty, "Vui lòng nhập câu hỏi.");
        }

        var (scopeLabel, contextData) = BuildRoleScopedContext(session);
        string systemPrompt =
            "Bạn là Trợ lý AI tích hợp trong Phần mềm Quản Lý Khu Chung Cư (QLCC). " +
            "Trả lời ngắn gọn, rõ ràng, chính xác bằng tiếng Việt CHỈ DỰA TRÊN dữ liệu được cung cấp bên dưới (phạm vi quyền của người dùng). " +
            "TUYỆT ĐỐI KHÔNG bịa đặt số liệu và KHÔNG tiết lộ thông tin ngoài phạm vi được cấp. " +
            "Nếu câu hỏi yêu cầu dữ liệu không có trong ngữ cảnh hoặc vượt quyền, hãy lịch sự từ chối và giải thích ngắn gọn.\n\n" +
            $"=== NGỮ CẢNH PHÂN QUYỀN ({scopeLabel}) ===\n{contextData}";

        var res = await GenerateTextAsync(systemPrompt, userQuestion.Trim(), expectJson: false).ConfigureAwait(false);
        return (res.Success, res.Text, res.Error);
    }
}
