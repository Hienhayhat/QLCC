using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ApartmentManager.DAL;
using ApartmentManager.DTO;
using ApartmentManager.Utilities;
using ClosedXML.Excel;
using Serilog;

namespace ApartmentManager.BLL;

/// <summary>
/// Business Logic Layer for Electricity & Water Utility Readings and ClosedXML Excel import/export.
/// </summary>
public static class UtilityReadingBLL
{
    public static List<UtilityReadingDTO> GetReadingsForPeriod(
        int month,
        int year,
        string serviceType,
        int? buildingId = null,
        int? floorNumber = null,
        bool includeVacant = false)
    {
        return UtilityReadingDAL.GetReadingsForPeriod(month, year, NormalizeServiceType(serviceType), buildingId, floorNumber, includeVacant);
    }

    public static List<UtilityReadingDTO> GetReadingsForResident(int userId)
    {
        var resident = ResidentDAL.GetResidentByUserID(userId);
        if (resident == null || resident.ApartmentID <= 0)
        {
            return new List<UtilityReadingDTO>();
        }

        return UtilityReadingDAL.GetReadingsByApartment(resident.ApartmentID);
    }

    public static decimal GetDefaultUnitPrice(string serviceType)
        => UtilityReadingDAL.GetDefaultUnitPrice(NormalizeServiceType(serviceType));

    public static (bool Success, string Message) UpdateDefaultUnitPrice(string serviceType, decimal unitPrice, int? userId)
    {
        if (unitPrice < 0)
        {
            return (false, "Đơn giá không được nhỏ hơn 0.");
        }

        bool ok = UtilityReadingDAL.SetDefaultUnitPrice(NormalizeServiceType(serviceType), unitPrice, userId);
        return ok
            ? (true, "Đã cập nhật đơn giá mặc định.")
            : (false, "Không thể lưu đơn giá mặc định.");
    }

    public static (bool Success, string Message, int SavedCount, int SkippedBilledCount) SaveReadingsBatch(
        IEnumerable<UtilityReadingDTO> readings,
        int? recordedByUserId)
    {
        var items = readings.ToList();
        if (items.Count == 0)
        {
            return (false, "Không có dữ liệu chỉ số để lưu.", 0, 0);
        }

        int saved = 0;
        int skippedBilled = 0;

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            foreach (var item in items)
            {
                if (item.IsBilled)
                {
                    skippedBilled++;
                    continue;
                }

                if (item.OldIndex < 0 || item.NewIndex < item.OldIndex)
                {
                    transaction.Rollback();
                    return (false, $"Căn hộ {item.ApartmentCode}: Chỉ số mới ({item.NewIndex:N2}) phải lớn hơn hoặc bằng chỉ số cũ ({item.OldIndex:N2}).", 0, 0);
                }

                if (item.UnitPrice < 0)
                {
                    transaction.Rollback();
                    return (false, $"Căn hộ {item.ApartmentCode}: Đơn giá không hợp lệ.", 0, 0);
                }

                item.ServiceType = NormalizeServiceType(item.ServiceType);
                item.Consumption = Math.Round(item.NewIndex - item.OldIndex, 2, MidpointRounding.AwayFromZero);
                item.TotalAmount = Math.Round(item.Consumption * item.UnitPrice, 0, MidpointRounding.AwayFromZero);
                item.ReadingDate = DateTime.Now;
                item.RecordedByUserId = recordedByUserId;

                if (UtilityReadingDAL.UpsertReading(item, connection, transaction))
                {
                    saved++;
                }
            }

            transaction.Commit();
            AuditLogDAL.LogAction(recordedByUserId, "SaveUtilityReadings", "UtilityReadings",
                description: $"Lưu {saved} chỉ số điện/nước (bỏ qua {skippedBilled} dòng đã xuất hóa đơn)");

            return (true, $"Đã lưu {saved} dòng chỉ số (bỏ qua {skippedBilled} dòng đã xuất hóa đơn).", saved, skippedBilled);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error saving utility readings batch");
            return (false, $"Lỗi lưu chỉ số: {ex.Message}", 0, 0);
        }
    }

    public static (bool Success, string Message) ExportExcelTemplate(
        string filePath,
        int month,
        int year,
        string serviceType,
        int? buildingId = null,
        int? floorNumber = null)
    {
        try
        {
            string normalizedType = NormalizeServiceType(serviceType);
            var rows = UtilityReadingDAL.GetReadingsForPeriod(month, year, normalizedType, buildingId, floorNumber, includeVacant: false);
            if (rows.Count == 0)
            {
                return (false, "Không có căn hộ hoạt động nào phù hợp bộ lọc để xuất mẫu Excel.");
            }

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add($"ChiSo_{normalizedType}_T{month:00}_{year}");

            string[] headers =
            {
                "Mã căn hộ",
                "Tòa nhà",
                "Tầng",
                "Chủ hộ / Cư dân",
                "Loại dịch vụ",
                "Tháng",
                "Năm",
                "Chỉ số cũ",
                "Chỉ số mới",
                "Đơn giá (VNĐ)"
            };

            for (int c = 0; c < headers.Length; c++)
            {
                var cell = ws.Cell(1, c + 1);
                cell.Value = headers[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromArgb(0, 48, 104);
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            int r = 2;
            foreach (var item in rows)
            {
                ws.Cell(r, 1).Value = item.ApartmentCode;
                ws.Cell(r, 2).Value = item.BuildingName;
                ws.Cell(r, 3).Value = item.FloorNumber;
                ws.Cell(r, 4).Value = item.ResidentName;
                ws.Cell(r, 5).Value = normalizedType;
                ws.Cell(r, 6).Value = month;
                ws.Cell(r, 7).Value = year;
                ws.Cell(r, 8).Value = (double)item.OldIndex;
                // Leave NewIndex blank for user entry unless already recorded
                if (item.HasReading)
                {
                    ws.Cell(r, 9).Value = (double)item.NewIndex;
                }
                else
                {
                    ws.Cell(r, 9).Value = string.Empty;
                }
                ws.Cell(r, 10).Value = (double)item.UnitPrice;
                ws.Cell(r, 9).Style.Fill.BackgroundColor = XLColor.FromArgb(255, 250, 224);
                r++;
            }

            ws.Columns().AdjustToContents();
            workbook.SaveAs(filePath);
            return (true, $"Đã xuất file mẫu gồm {rows.Count} căn hộ.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error exporting utility reading Excel template");
            return (false, $"Lỗi xuất mẫu Excel: {ex.Message}");
        }
    }

    public static (bool Success, string Message, UtilityExcelImportPreview Preview) ParseAndValidateExcelImport(
        string filePath,
        int month,
        int year,
        string serviceType)
    {
        string normalizedType = NormalizeServiceType(serviceType);
        var preview = new UtilityExcelImportPreview
        {
            ServiceType = normalizedType,
            Month = month,
            Year = year
        };

        try
        {
            var periodRows = UtilityReadingDAL.GetReadingsForPeriod(month, year, normalizedType, includeVacant: true);
            var lookup = periodRows
                .GroupBy(x => x.ApartmentCode.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            decimal defaultRate = UtilityReadingDAL.GetDefaultUnitPrice(normalizedType);

            using var workbook = new XLWorkbook(filePath);
            var ws = workbook.Worksheets.First();
            int lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

            for (int r = 2; r <= lastRow; r++)
            {
                string aptCode = ws.Cell(r, 1).GetString().Trim();
                string newIndexRaw = ws.Cell(r, 9).GetString().Trim();

                if (string.IsNullOrWhiteSpace(aptCode) && string.IsNullOrWhiteSpace(newIndexRaw))
                {
                    continue;
                }

                var rowResult = new UtilityExcelImportRow
                {
                    RowNumber = r,
                    ApartmentCode = aptCode
                };

                if (string.IsNullOrWhiteSpace(aptCode) || !lookup.TryGetValue(aptCode, out var existing))
                {
                    rowResult.IsValid = false;
                    rowResult.ErrorMessage = "Không tìm thấy mã căn hộ trong hệ thống.";
                    preview.InvalidRows.Add(rowResult);
                    continue;
                }

                rowResult.ApartmentId = existing.ApartmentId;
                rowResult.ResidentName = existing.ResidentName;
                rowResult.OldIndex = existing.OldIndex;

                if (existing.IsBilled)
                {
                    rowResult.IsValid = false;
                    rowResult.ErrorMessage = "Kỳ này căn hộ đã được xuất hóa đơn (IsBilled = true).";
                    preview.InvalidRows.Add(rowResult);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(newIndexRaw))
                {
                    rowResult.IsValid = false;
                    rowResult.ErrorMessage = "Thiếu chỉ số mới.";
                    preview.InvalidRows.Add(rowResult);
                    continue;
                }

                if (!TryParseDecimal(ws.Cell(r, 9), out decimal newIndex) || newIndex < 0)
                {
                    rowResult.IsValid = false;
                    rowResult.ErrorMessage = $"Chỉ số mới không hợp lệ ('{newIndexRaw}').";
                    preview.InvalidRows.Add(rowResult);
                    continue;
                }

                // Allow explicit OldIndex from sheet if provided & valid when DB has no reading yet; else keep DB OldIndex
                decimal oldIndex = existing.OldIndex;
                if (oldIndex == 0 && TryParseDecimal(ws.Cell(r, 8), out decimal sheetOld) && sheetOld >= 0)
                {
                    oldIndex = sheetOld;
                }

                if (newIndex < oldIndex)
                {
                    rowResult.IsValid = false;
                    rowResult.OldIndex = oldIndex;
                    rowResult.NewIndex = newIndex;
                    rowResult.ErrorMessage = $"Chỉ số mới ({newIndex:N2}) nhỏ hơn chỉ số cũ ({oldIndex:N2}).";
                    preview.InvalidRows.Add(rowResult);
                    continue;
                }

                decimal unitPrice = defaultRate;
                if (TryParseDecimal(ws.Cell(r, 10), out decimal sheetRate) && sheetRate > 0)
                {
                    unitPrice = sheetRate;
                }

                rowResult.OldIndex = oldIndex;
                rowResult.NewIndex = newIndex;
                rowResult.Consumption = Math.Round(newIndex - oldIndex, 2, MidpointRounding.AwayFromZero);
                rowResult.UnitPrice = unitPrice;
                rowResult.TotalAmount = Math.Round(rowResult.Consumption * unitPrice, 0, MidpointRounding.AwayFromZero);
                rowResult.IsValid = true;
                preview.ValidRows.Add(rowResult);
            }

            return (true, $"Đọc thành công: {preview.ValidRows.Count} dòng hợp lệ, {preview.InvalidRows.Count} dòng lỗi.", preview);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error importing utility readings from Excel: {FilePath}", filePath);
            return (false, $"Lỗi đọc file Excel: {ex.Message}", preview);
        }
    }

    private static bool TryParseDecimal(IXLCell cell, out decimal value)
    {
        if (cell.DataType == XLDataType.Number)
        {
            value = Convert.ToDecimal(cell.GetDouble());
            return true;
        }

        string raw = cell.GetString().Trim();
        if (decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        return decimal.TryParse(raw, NumberStyles.Any, new CultureInfo("vi-VN"), out value);
    }

    public static string NormalizeServiceType(string? serviceType)
    {
        if (string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(serviceType, "Nước", StringComparison.OrdinalIgnoreCase))
        {
            return "Water";
        }

        return "Electricity";
    }
}
