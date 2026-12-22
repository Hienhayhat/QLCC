using System;
using System.Collections.Generic;

namespace ApartmentManager.DTO;

/// <summary>
/// Data Transfer Object for monthly Electricity/Water meter readings.
/// </summary>
public class UtilityReadingDTO
{
    public int Id { get; set; }
    public int ApartmentId { get; set; }
    public string ApartmentCode { get; set; } = string.Empty;
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public int FloorNumber { get; set; }
    public string ResidentName { get; set; } = string.Empty;
    public string ApartmentStatus { get; set; } = string.Empty;
    public string ServiceType { get; set; } = "Electricity"; // Electricity | Water
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal OldIndex { get; set; }
    public decimal NewIndex { get; set; }
    public decimal Consumption { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime ReadingDate { get; set; } = DateTime.Now;
    public bool IsBilled { get; set; }
    public int? RecordedByUserId { get; set; }
    public bool HasReading => Id > 0;
}

public class UtilityExcelImportRow
{
    public int RowNumber { get; set; }
    public string ApartmentCode { get; set; } = string.Empty;
    public int ApartmentId { get; set; }
    public string ResidentName { get; set; } = string.Empty;
    public decimal OldIndex { get; set; }
    public decimal NewIndex { get; set; }
    public decimal Consumption { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalAmount { get; set; }
    public bool IsValid { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
}

public class UtilityExcelImportPreview
{
    public string ServiceType { get; set; } = "Electricity";
    public int Month { get; set; }
    public int Year { get; set; }
    public List<UtilityExcelImportRow> ValidRows { get; set; } = new();
    public List<UtilityExcelImportRow> InvalidRows { get; set; } = new();
}
