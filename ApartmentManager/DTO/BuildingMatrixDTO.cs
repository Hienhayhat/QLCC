using System;
using System.Collections.Generic;

namespace ApartmentManager.DTO;

/// <summary>
/// Eager-loaded apartment card projection for Visual Building Matrix (avoids N+1 queries).
/// </summary>
public class BuildingMatrixCardDTO
{
    public int ApartmentID { get; set; }
    public string ApartmentCode { get; set; } = string.Empty;
    public int BuildingID { get; set; }
    public string BuildingName { get; set; } = string.Empty;
    public string BlockName { get; set; } = string.Empty;
    public int FloorNumber { get; set; }
    public decimal Area { get; set; }
    public string ApartmentType { get; set; } = string.Empty;
    public string Status { get; set; } = "Empty";

    // Resident / Household
    public string PrimaryResidentName { get; set; } = string.Empty;
    public string PrimaryResidentPhone { get; set; } = string.Empty;
    public string PrimaryResidentEmail { get; set; } = string.Empty;
    public int HouseholdCount { get; set; }

    // Vehicles
    public List<string> Vehicles { get; set; } = new();

    // Active Lease Contract
    public string ContractSummary { get; set; } = "Chưa có hợp đồng hiệu lực";
    public DateTime? ContractEndDate { get; set; }

    // Financial & Maintenance status
    public int UnpaidInvoiceCount { get; set; }
    public int OverdueInvoiceCount { get; set; }
    public decimal TotalUnpaidDebt { get; set; }
    public int OpenMaintenanceCount { get; set; }
    public List<string> OpenMaintenanceItems { get; set; } = new();

    public bool HasDebtAlert => OverdueInvoiceCount > 0 || TotalUnpaidDebt > 0;
    public bool HasMaintenanceAlert =>
        OpenMaintenanceCount > 0 ||
        string.Equals(Status, "Maintenance", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Visual priority: Coral Red (Debt/Maintenance) > Amber (Renting) > Green (Occupied) > Gray (Vacant).
    /// </summary>
    public string VisualCategory
    {
        get
        {
            if (HasDebtAlert || HasMaintenanceAlert) return "Alert";
            if (string.Equals(Status, "Renting", StringComparison.OrdinalIgnoreCase)) return "Renting";
            if (string.Equals(Status, "Occupied", StringComparison.OrdinalIgnoreCase)) return "Occupied";
            return "Vacant";
        }
    }
}
