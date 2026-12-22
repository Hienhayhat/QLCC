using System;
using System.Collections.Generic;
using ApartmentManager.DAL;
using ApartmentManager.DTO;
using ApartmentManager.Utilities;
using Serilog;

using System.Linq;
namespace ApartmentManager.BLL;

/// <summary>
/// Business Logic Layer for Invoice management
/// </summary>
public class InvoiceBLL
{
    /// <summary>
    /// Get invoice by ID with validation
    /// </summary>
    public static dynamic? GetInvoiceByID(int invoiceID)
    {
        try
        {
            if (invoiceID <= 0)
            {
                Log.Warning("Invalid invoice ID: {InvoiceID}", invoiceID);
                return null;
            }

            return InvoiceDAL.GetInvoiceByID(invoiceID);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting invoice: {InvoiceID}", invoiceID);
            return null;
        }
    }

    /// <summary>
    /// Get all unpaid invoices
    /// </summary>
    public static List<dynamic> GetUnpaidInvoices()
    {
        try
        {
            return InvoiceDAL.GetUnpaidInvoices().Cast<dynamic>().ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting unpaid invoices");
            return new List<dynamic>();
        }
    }

    /// <summary>
    /// Get all invoices.
    /// </summary>
    public static List<InvoiceDTO> GetAllInvoices()
    {
        try
        {
            return InvoiceDAL.GetAllInvoices();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting all invoices");
            return new List<InvoiceDTO>();
        }
    }

    /// <summary>
    /// Get unpaid invoices for a resident.
    /// </summary>
    public static List<InvoiceDTO> GetUnpaidInvoicesByResident(int residentID)
    {
        try
        {
            if (residentID <= 0)
                return new List<InvoiceDTO>();

            return InvoiceDAL.GetInvoicesByResident(residentID)
                .Where(i => string.Equals(i.PaymentStatus, "Unpaid", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(i.PaymentStatus, "PartiallyPaid", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(i.PaymentStatus, "Partial", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(i.PaymentStatus, "Overdue", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(i.PaymentStatus, "Pending", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting unpaid invoices for resident: {ResidentID}", residentID);
            return new List<InvoiceDTO>();
        }
    }

    /// <summary>
    /// Create invoice with validation
    /// </summary>
    public static (bool Success, string Message, int InvoiceID) CreateInvoice(
        int apartmentID, int month, int year, DateTime dueDate, decimal totalAmount, string? note = null)
    {
        try
        {
            // Validation
            if (apartmentID <= 0)
                return (false, "Invalid apartment ID", 0);

            if (month < 1 || month > 12)
                return (false, "Month must be between 1 and 12", 0);

            if (year < 2000 || year > DateTime.Now.Year + 5)
                return (false, "Invalid year", 0);

            if (dueDate < DateTime.Now.Date)
                return (false, "Due date cannot be in the past", 0);

            if (totalAmount <= 0)
                return (false, "Total amount must be greater than 0", 0);

            // Check if invoice already exists for this apartment/month/year
            if (InvoiceDAL.InvoiceExists(apartmentID, month, year))
                return (false, "Invoice already exists for this apartment in the specified month/year", 0);

            int invoiceID = InvoiceDAL.CreateInvoice(apartmentID, month, year, dueDate, totalAmount, note);
            Log.Information("Invoice created via BLL: {InvoiceID}", invoiceID);

            return (true, "Invoice created successfully", invoiceID);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error creating invoice");
            return (false, $"Error creating invoice: {ex.Message}", 0);
        }
    }

    /// <summary>
    /// Backward-compatible invoice creation overload used by older tests.
    /// </summary>
    public static (bool Success, string Message, int InvoiceID) CreateInvoice(
        int residentID, DateTime invoiceDate, decimal totalAmount, string monthName, int year, string? note = null)
    {
        try
        {
            if (residentID <= 0)
                return (false, "Invalid resident ID", 0);

            var resident = ResidentDAL.GetResidentByID(residentID);
            if (resident == null || resident.ApartmentID <= 0)
                return (false, "Resident not found", 0);
            int invoiceID = InvoiceDAL.CreateInvoice(residentID, invoiceDate, totalAmount, monthName, year, note);

            if (invoiceID > 0)
                return (true, "Invoice created successfully", invoiceID);

            return (false, "Failed to create invoice", 0);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error creating invoice (compatibility overload)");
            return (false, $"Error creating invoice: {ex.Message}", 0);
        }
    }

    /// <summary>
    /// Update invoice with validation
    /// </summary>
    public static (bool Success, string Message) UpdateInvoice(
        int invoiceID, DateTime dueDate, decimal totalAmount, string? note = null)
    {
        try
        {
            if (invoiceID <= 0)
                return (false, "Invalid invoice ID");

            if (dueDate < DateTime.Now.Date)
                return (false, "Due date cannot be in the past");

            if (totalAmount <= 0)
                return (false, "Total amount must be greater than 0");

            bool success = InvoiceDAL.UpdateInvoice(invoiceID, dueDate, totalAmount, note);

            if (success)
            {
                Log.Information("Invoice updated via BLL: {InvoiceID}", invoiceID);
                return (true, "Invoice updated successfully");
            }

            return (false, "Failed to update invoice");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error updating invoice: {InvoiceID}", invoiceID);
            return (false, $"Error updating invoice: {ex.Message}");
        }
    }

    /// <summary>
    /// Record payment with automatic status update
    /// </summary>
    public static (bool Success, string Message) RecordPayment(int invoiceID, decimal amountPaid)
    {
        try
        {
            if (invoiceID <= 0)
                return (false, "Invalid invoice ID");

            if (amountPaid <= 0)
                return (false, "Payment amount must be greater than 0");

            var invoice = InvoiceDAL.GetInvoiceByID(invoiceID);
            if (invoice == null)
                return (false, "Invoice not found");

            decimal newPaidAmount = invoice.PaidAmount + amountPaid;
            decimal remainingBeforePayment = invoice.RemainingAmount > 0
                ? invoice.RemainingAmount
                : Math.Max(0m, invoice.TotalAmount - invoice.PaidAmount);

            if (amountPaid > remainingBeforePayment || newPaidAmount > invoice.TotalAmount)
                return (false, $"Payment exceeds invoice total. Remaining: {remainingBeforePayment}");

            string newStatus = "Unpaid";
            if (newPaidAmount >= invoice.TotalAmount)
                newStatus = "Paid";
            else if (newPaidAmount > 0)
                newStatus = "PartiallyPaid";

            bool success = InvoiceDAL.UpdatePaymentStatus(invoiceID, newStatus, newPaidAmount);

            if (success)
            {
                Log.Information("Payment recorded for invoice {InvoiceID}: {Amount}", invoiceID, amountPaid);
                return (true, $"Payment recorded successfully. Status: {newStatus}");
            }

            return (false, "Failed to record payment");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error recording payment for invoice: {InvoiceID}", invoiceID);
            return (false, $"Error recording payment: {ex.Message}");
        }
    }

    /// <summary>
    /// Backward-compatible payment recording overload.
    /// </summary>
    public static (bool Success, string Message) RecordPayment(int invoiceID, decimal amountPaid, DateTime paymentDate, string paymentMethod)
    {
        return RecordPayment(invoiceID, amountPaid);
    }

    /// <summary>
    /// Get invoices by apartment
    /// </summary>
    public static List<dynamic> GetInvoicesByApartment(int apartmentID)
    {
        try
        {
            if (apartmentID <= 0)
                return new List<dynamic>();

            return InvoiceDAL.GetInvoicesByApartment(apartmentID).Cast<dynamic>().ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting invoices by apartment: {ApartmentID}", apartmentID);
            return new List<dynamic>();
        }
    }

    /// <summary>
    /// Get invoices by month
    /// </summary>
    public static List<dynamic> GetInvoicesByMonth(int month, int year)
    {
        try
        {
            if (month < 1 || month > 12 || year < 2000)
                return new List<dynamic>();

            return InvoiceDAL.GetInvoicesByMonth(month, year).Cast<dynamic>().ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting invoices by month: {Month}/{Year}", month, year);
            return new List<dynamic>();
        }
    }

    /// <summary>
    /// Get debt summary for apartment
    /// </summary>
    public static dynamic? GetApartmentDebtSummary(int apartmentID)
    {
        try
        {
            if (apartmentID <= 0)
                return null;

            return InvoiceDAL.GetApartmentDebtSummary(apartmentID);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting debt summary for apartment: {ApartmentID}", apartmentID);
            return null;
        }
    }

    /// <summary>
    /// Get invoice statistics in the legacy test-friendly shape.
    /// </summary>
    public static dynamic GetInvoiceStatistics()
    {
        try
        {
            var invoices = InvoiceDAL.GetAllInvoices();

            int totalInvoices = invoices.Count;
            int paidInvoices = invoices.Count(i => string.Equals(i.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase));
            int unpaidInvoices = invoices.Count(i =>
                string.Equals(i.PaymentStatus, "Unpaid", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(i.PaymentStatus, "PartiallyPaid", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(i.PaymentStatus, "Partial", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(i.PaymentStatus, "Overdue", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(i.PaymentStatus, "Pending", StringComparison.OrdinalIgnoreCase));

            decimal collectionRate = totalInvoices > 0
                ? (decimal)((paidInvoices * 100) / totalInvoices)
                : 0m;

            return new
            {
                TotalInvoices = totalInvoices,
                PaidInvoices = paidInvoices,
                UnpaidInvoices = unpaidInvoices,
                CollectionRate = collectionRate
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting invoice statistics");
            return new { TotalInvoices = 0, PaidInvoices = 0, UnpaidInvoices = 0, CollectionRate = 0m };
        }
    }

    /// <summary>
    /// Get financial statistics
    /// </summary>
    public static dynamic GetFinancialStatistics()
    {
        try
        {
            var allInvoices = InvoiceDAL.GetUnpaidInvoices();
            var paidInvoices = InvoiceDAL.GetInvoicesByStatus("Paid");

            decimal totalOutstanding = allInvoices.Sum(i => i.RemainingAmount > 0 ? i.RemainingAmount : (decimal)(i.TotalAmount - i.PaidAmount));
            decimal totalCollected = paidInvoices.Sum(i => (decimal)i.TotalAmount);

            var stats = new
            {
                TotalInvoices = allInvoices.Count + paidInvoices.Count,
                PaidInvoices = paidInvoices.Count,
                UnpaidInvoices = allInvoices.Count(i => i.PaymentStatus == "Unpaid" || i.PaymentStatus == "Pending" || i.PaymentStatus == "Overdue"),
                PartialPayments = allInvoices.Count(i => i.PaymentStatus == "PartiallyPaid" || i.PaymentStatus == "Partial"),
                TotalOutstanding = totalOutstanding.ToString("F2"),
                TotalCollected = totalCollected.ToString("F2"),
                CollectionRate = (allInvoices.Count + paidInvoices.Count) > 0 
                    ? ((paidInvoices.Count * 100.0) / (allInvoices.Count + paidInvoices.Count)).ToString("F2") + "%"
                    : "0%"
            };

            return stats;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting financial statistics");
            return null;
        }
    }

    /// <summary>
    /// Delete invoice
    /// </summary>
    public static (bool Success, string Message) DeleteInvoice(int invoiceID)
    {
        try
        {
            if (invoiceID <= 0)
                return (false, "Invalid invoice ID");

            var invoice = InvoiceDAL.GetInvoiceByID(invoiceID);
            if (invoice == null)
                return (false, "Invoice not found");

            // Don't allow deletion of paid invoices for audit purposes
            if (invoice.PaymentStatus == "Paid")
                return (false, "Cannot delete paid invoices for audit purposes");

            bool success = InvoiceDAL.DeleteInvoice(invoiceID);

            if (success)
            {
                Log.Information("Invoice deleted via BLL: {InvoiceID}", invoiceID);
                return (true, "Invoice deleted successfully");
            }

            return (false, "Failed to delete invoice");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error deleting invoice: {InvoiceID}", invoiceID);
            return (false, $"Error deleting invoice: {ex.Message}");
        }
    }

    /// <summary>
    /// Get overdue invoices
    /// </summary>
    public static List<dynamic> GetOverdueInvoices()
    {
        try
        {
            var unpaidInvoices = InvoiceDAL.GetUnpaidInvoices();
            return unpaidInvoices.Where(i => i.DueDate < DateTime.Now.Date).Cast<dynamic>().ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error getting overdue invoices");
            return new List<dynamic>();
        }
    }

    /// <summary>
    /// Generate monthly invoices in batch for all occupied/renting apartments that do not yet have an invoice for the given month/year.
    /// </summary>
    public static (bool Success, string Message, int CreatedCount, int SkippedCount) GenerateMonthlyInvoices(
        int month,
        int year,
        decimal managementFeePerM2,
        decimal parkingFeePerVehicle,
        decimal utilityBaseFee)
    {
        try
        {
            if (month < 1 || month > 12)
                return (false, "Tháng phải từ 1 đến 12.", 0, 0);

            if (year < 2000 || year > DateTime.Now.Year + 2)
                return (false, "Năm không hợp lệ.", 0, 0);

            if (managementFeePerM2 < 0 || parkingFeePerVehicle < 0 || utilityBaseFee < 0)
                return (false, "Đơn giá phí không được âm.", 0, 0);

            var apartments = ApartmentDAL.GetAllApartments()
                .Where(a => string.Equals(a.Status, "Occupied", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(a.Status, "Renting", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (apartments.Count == 0)
                return (false, "Không có căn hộ nào đang ở hoặc cho thuê để tạo hóa đơn.", 0, 0);

            var existingIds = InvoiceDAL.GetInvoicesByMonth(month, year)
                .Select(i => i.ApartmentID)
                .ToHashSet();

            var vehiclesByApartment = VehicleDAL.GetAllVehicles()
                .Where(v => string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .GroupBy(v => v.ApartmentID)
                .ToDictionary(g => g.Key, g => g.Count());

            var unbilledUtilitiesByApartment = UtilityReadingDAL.GetUnbilledReadingsForMonth(month, year)
                .GroupBy(u => u.ApartmentId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var billedReadingIds = new List<int>();
            var dueDate = new DateTime(year, month, Math.Min(15, DateTime.DaysInMonth(year, month)));
            int created = 0;
            int skipped = 0;

            foreach (var apt in apartments)
            {
                if (existingIds.Contains(apt.ApartmentID))
                {
                    skipped++;
                    continue;
                }

                decimal mgmtFee = Math.Round(apt.Area * managementFeePerM2, 0, MidpointRounding.AwayFromZero);
                int vehicleCount = vehiclesByApartment.TryGetValue(apt.ApartmentID, out int count) ? count : 0;
                decimal parkingFee = vehicleCount * parkingFeePerVehicle;

                decimal electricFee = 0m;
                decimal waterFee = 0m;
                List<UtilityReadingDTO>? aptReadings = null;
                if (unbilledUtilitiesByApartment.TryGetValue(apt.ApartmentID, out aptReadings))
                {
                    electricFee = aptReadings
                        .Where(r => string.Equals(r.ServiceType, "Electricity", StringComparison.OrdinalIgnoreCase))
                        .Sum(r => r.TotalAmount);
                    waterFee = aptReadings
                        .Where(r => string.Equals(r.ServiceType, "Water", StringComparison.OrdinalIgnoreCase))
                        .Sum(r => r.TotalAmount);
                }

                decimal totalAmount = mgmtFee + parkingFee + utilityBaseFee + electricFee + waterFee;

                if (totalAmount <= 0)
                {
                    skipped++;
                    continue;
                }

                string utilitySummary = (electricFee > 0 || waterFee > 0)
                    ? $" + Điện {electricFee:N0}đ + Nước {waterFee:N0}đ"
                    : string.Empty;
                string note = $"Tạo tự động T{month:00}/{year}: QL {mgmtFee:N0}đ + Xe ({vehicleCount}) {parkingFee:N0}đ + DV {utilityBaseFee:N0}đ{utilitySummary}";
                int invoiceId = InvoiceDAL.CreateInvoice(apt.ApartmentID, month, year, dueDate, totalAmount, note);
                if (invoiceId > 0)
                {
                    if (electricFee > 0)
                    {
                        UtilityReadingDAL.AddUtilityInvoiceDetail(invoiceId, "Electricity", electricFee);
                    }
                    if (waterFee > 0)
                    {
                        UtilityReadingDAL.AddUtilityInvoiceDetail(invoiceId, "Water", waterFee);
                    }
                    if (aptReadings != null)
                    {
                        billedReadingIds.AddRange(aptReadings.Select(r => r.Id));
                    }
                    created++;
                }
            }

            if (billedReadingIds.Count > 0)
            {
                UtilityReadingDAL.MarkReadingsAsBilled(billedReadingIds);
            }

            Log.Information("Batch monthly invoices generated for {Month}/{Year}: Created={Created}, Skipped={Skipped}, BilledReadings={Readings}",
                month, year, created, skipped, billedReadingIds.Count);

            string utilityMsg = billedReadingIds.Count > 0
                ? $" (đã gộp & chốt {billedReadingIds.Count} chỉ số điện/nước)"
                : string.Empty;

            return (true, $"Đã tạo {created} hóa đơn mới{utilityMsg}, bỏ qua {skipped} căn hộ đã có hóa đơn T{month:00}/{year}.", created, skipped);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "BLL Error generating batch monthly invoices for {Month}/{Year}", month, year);
            return (false, $"Lỗi tạo hóa đơn hàng loạt: {ex.Message}", 0, 0);
        }
    }
}


