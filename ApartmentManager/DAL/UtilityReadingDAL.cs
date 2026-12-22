using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using ApartmentManager.DTO;
using ApartmentManager.Utilities;
using Microsoft.Data.SqlClient;
using Serilog;

namespace ApartmentManager.DAL;

/// <summary>
/// Data Access Layer for Electricity & Water meter readings (Single Source of Truth).
/// </summary>
public static class UtilityReadingDAL
{
    private static bool _schemaEnsured;

    public static void EnsureSchema()
    {
        if (_schemaEnsured)
        {
            return;
        }

        try
        {
            const string sql = @"
IF OBJECT_ID(N'dbo.UtilityReadings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UtilityReadings
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_UtilityReadings PRIMARY KEY,
        ApartmentId INT NOT NULL,
        ServiceType NVARCHAR(30) NOT NULL,
        [Month] INT NOT NULL,
        [Year] INT NOT NULL,
        OldIndex DECIMAL(18,2) NOT NULL CONSTRAINT DF_UtilityReadings_OldIndex DEFAULT 0,
        NewIndex DECIMAL(18,2) NOT NULL CONSTRAINT DF_UtilityReadings_NewIndex DEFAULT 0,
        Consumption DECIMAL(18,2) NOT NULL CONSTRAINT DF_UtilityReadings_Consumption DEFAULT 0,
        UnitPrice DECIMAL(18,2) NOT NULL CONSTRAINT DF_UtilityReadings_UnitPrice DEFAULT 0,
        TotalAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_UtilityReadings_TotalAmount DEFAULT 0,
        ReadingDate DATETIME2(0) NOT NULL CONSTRAINT DF_UtilityReadings_ReadingDate DEFAULT GETDATE(),
        IsBilled BIT NOT NULL CONSTRAINT DF_UtilityReadings_IsBilled DEFAULT 0,
        RecordedByUserId INT NULL,
        CONSTRAINT FK_UtilityReadings_Apartments FOREIGN KEY (ApartmentId) REFERENCES dbo.Apartments(ApartmentID),
        CONSTRAINT FK_UtilityReadings_Users FOREIGN KEY (RecordedByUserId) REFERENCES dbo.Users(UserID)
    );
    CREATE UNIQUE INDEX UX_UtilityReadings_Apt_Type_Period ON dbo.UtilityReadings(ApartmentId, ServiceType, [Month], [Year]);
    CREATE INDEX IX_UtilityReadings_Period_Billed ON dbo.UtilityReadings([Year], [Month], IsBilled);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.SystemConfig WHERE ConfigKey = N'ElectricityUnitPrice')
    INSERT INTO dbo.SystemConfig (ConfigKey, ConfigValue, Description, UpdatedAt)
    VALUES (N'ElectricityUnitPrice', N'3500', N'Đơn giá điện mặc định (VNĐ/kWh)', GETDATE());

IF NOT EXISTS (SELECT 1 FROM dbo.SystemConfig WHERE ConfigKey = N'WaterUnitPrice')
    INSERT INTO dbo.SystemConfig (ConfigKey, ConfigValue, Description, UpdatedAt)
    VALUES (N'WaterUnitPrice', N'15000', N'Đơn giá nước mặc định (VNĐ/m3)', GETDATE());
";
            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand(sql, connection);
            connection.Open();
            command.ExecuteNonQuery();
            _schemaEnsured = true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error ensuring UtilityReadings schema");
        }
    }

    public static decimal GetDefaultUnitPrice(string serviceType)
    {
        EnsureSchema();
        string key = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase)
            ? "WaterUnitPrice"
            : "ElectricityUnitPrice";
        decimal fallback = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase) ? 15000m : 3500m;

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand("SELECT ConfigValue FROM dbo.SystemConfig WHERE ConfigKey = @Key", connection);
            command.Parameters.AddWithValue("@Key", key);
            connection.Open();
            object? value = command.ExecuteScalar();
            if (value != null && decimal.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed) && parsed >= 0)
            {
                return parsed;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed reading default unit price for {ServiceType}", serviceType);
        }

        return fallback;
    }

    public static bool SetDefaultUnitPrice(string serviceType, decimal unitPrice, int? userId)
    {
        EnsureSchema();
        string key = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase)
            ? "WaterUnitPrice"
            : "ElectricityUnitPrice";
        string desc = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase)
            ? "Đơn giá nước mặc định (VNĐ/m3)"
            : "Đơn giá điện mặc định (VNĐ/kWh)";

        try
        {
            const string sql = @"
IF EXISTS (SELECT 1 FROM dbo.SystemConfig WHERE ConfigKey = @Key)
    UPDATE dbo.SystemConfig SET ConfigValue = @Value, UpdatedAt = GETDATE(), UpdatedBy = @UserId WHERE ConfigKey = @Key;
ELSE
    INSERT INTO dbo.SystemConfig (ConfigKey, ConfigValue, Description, UpdatedAt, UpdatedBy)
    VALUES (@Key, @Value, @Desc, GETDATE(), @UserId);";

            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@Key", key);
            command.Parameters.AddWithValue("@Value", unitPrice.ToString("0.##", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("@Desc", desc);
            command.Parameters.AddWithValue("@UserId", userId.HasValue ? userId.Value : DBNull.Value);
            connection.Open();
            command.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error setting default unit price for {ServiceType}", serviceType);
            return false;
        }
    }

    /// <summary>
    /// Returns all active/occupied/renting apartments for the selected period with existing readings
    /// and auto-resolved previous month's NewIndex as OldIndex (0 if none exists).
    /// </summary>
    public static List<UtilityReadingDTO> GetReadingsForPeriod(
        int month,
        int year,
        string serviceType,
        int? buildingId = null,
        int? floorNumber = null,
        bool includeVacant = false)
    {
        EnsureSchema();
        var list = new List<UtilityReadingDTO>();
        decimal defaultRate = GetDefaultUnitPrice(serviceType);

        int prevMonth = month == 1 ? 12 : month - 1;
        int prevYear = month == 1 ? year - 1 : year;

        const string sql = @"
SELECT
    ISNULL(cur.Id, 0) AS Id,
    a.ApartmentID,
    a.ApartmentCode,
    b.BuildingID,
    b.BuildingName,
    f.FloorNumber,
    ISNULL(res.FullName, N'') AS ResidentName,
    a.Status AS ApartmentStatus,
    ISNULL(cur.OldIndex, ISNULL(prev.NewIndex, 0)) AS OldIndex,
    ISNULL(cur.NewIndex, ISNULL(prev.NewIndex, 0)) AS NewIndex,
    ISNULL(cur.Consumption, 0) AS Consumption,
    ISNULL(cur.UnitPrice, @DefaultRate) AS UnitPrice,
    ISNULL(cur.TotalAmount, 0) AS TotalAmount,
    ISNULL(cur.ReadingDate, GETDATE()) AS ReadingDate,
    ISNULL(cur.IsBilled, 0) AS IsBilled,
    cur.RecordedByUserId
FROM dbo.Apartments a
INNER JOIN dbo.Floors f ON f.FloorID = a.FloorID
INNER JOIN dbo.Blocks bl ON bl.BlockID = f.BlockID
INNER JOIN dbo.Buildings b ON b.BuildingID = bl.BuildingID
OUTER APPLY (
    SELECT TOP 1 r.FullName
    FROM dbo.Residents r
    WHERE r.ApartmentID = a.ApartmentID AND r.Status = N'Active'
    ORDER BY CASE WHEN r.RelationshipWithOwner IN (N'Chủ hộ', N'Owner') THEN 0 ELSE 1 END, r.ResidentID
) res
LEFT JOIN dbo.UtilityReadings cur
    ON cur.ApartmentId = a.ApartmentID
   AND cur.ServiceType = @ServiceType
   AND cur.[Month] = @Month
   AND cur.[Year] = @Year
OUTER APPLY (
    SELECT TOP 1 ur.NewIndex
    FROM dbo.UtilityReadings ur
    WHERE ur.ApartmentId = a.ApartmentID
      AND ur.ServiceType = @ServiceType
      AND (ur.[Year] < @Year OR (ur.[Year] = @Year AND ur.[Month] < @Month))
    ORDER BY ur.[Year] DESC, ur.[Month] DESC
) prev
WHERE (@IncludeVacant = 1 OR a.Status IN (N'Occupied', N'Renting') OR cur.Id IS NOT NULL)
  AND (@BuildingId IS NULL OR b.BuildingID = @BuildingId)
  AND (@FloorNumber IS NULL OR f.FloorNumber = @FloorNumber)
ORDER BY b.BuildingName, f.FloorNumber, a.ApartmentCode;";

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ServiceType", serviceType);
            command.Parameters.AddWithValue("@Month", month);
            command.Parameters.AddWithValue("@Year", year);
            command.Parameters.AddWithValue("@DefaultRate", defaultRate);
            command.Parameters.AddWithValue("@IncludeVacant", includeVacant ? 1 : 0);
            command.Parameters.AddWithValue("@BuildingId", buildingId.HasValue && buildingId.Value > 0 ? buildingId.Value : DBNull.Value);
            command.Parameters.AddWithValue("@FloorNumber", floorNumber.HasValue && floorNumber.Value > 0 ? floorNumber.Value : DBNull.Value);

            connection.Open();
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new UtilityReadingDTO
                {
                    Id = reader.GetInt32(0),
                    ApartmentId = reader.GetInt32(1),
                    ApartmentCode = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    BuildingId = reader.GetInt32(3),
                    BuildingName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    FloorNumber = reader.GetInt32(5),
                    ResidentName = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                    ApartmentStatus = reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                    ServiceType = serviceType,
                    Month = month,
                    Year = year,
                    OldIndex = reader.GetDecimal(8),
                    NewIndex = reader.GetDecimal(9),
                    Consumption = reader.GetDecimal(10),
                    UnitPrice = reader.GetDecimal(11),
                    TotalAmount = reader.GetDecimal(12),
                    ReadingDate = reader.GetDateTime(13),
                    IsBilled = reader.GetBoolean(14),
                    RecordedByUserId = reader.IsDBNull(15) ? null : reader.GetInt32(15)
                });
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting utility readings for {ServiceType} {Month}/{Year}", serviceType, month, year);
        }

        return list;
    }

    /// <summary>
    /// Strictly scoped read-only utility history for a specific apartment (Resident role).
    /// </summary>
    public static List<UtilityReadingDTO> GetReadingsByApartment(int apartmentId)
    {
        EnsureSchema();
        var list = new List<UtilityReadingDTO>();

        const string sql = @"
SELECT
    ur.Id, ur.ApartmentId, a.ApartmentCode, b.BuildingID, b.BuildingName, f.FloorNumber,
    ur.ServiceType, ur.[Month], ur.[Year], ur.OldIndex, ur.NewIndex, ur.Consumption,
    ur.UnitPrice, ur.TotalAmount, ur.ReadingDate, ur.IsBilled, ur.RecordedByUserId
FROM dbo.UtilityReadings ur
INNER JOIN dbo.Apartments a ON a.ApartmentID = ur.ApartmentId
INNER JOIN dbo.Floors f ON f.FloorID = a.FloorID
INNER JOIN dbo.Blocks bl ON bl.BlockID = f.BlockID
INNER JOIN dbo.Buildings b ON b.BuildingID = bl.BuildingID
WHERE ur.ApartmentId = @ApartmentId
ORDER BY ur.[Year] DESC, ur.[Month] DESC, ur.ServiceType;";

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ApartmentId", apartmentId);
            connection.Open();
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new UtilityReadingDTO
                {
                    Id = reader.GetInt32(0),
                    ApartmentId = reader.GetInt32(1),
                    ApartmentCode = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    BuildingId = reader.GetInt32(3),
                    BuildingName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    FloorNumber = reader.GetInt32(5),
                    ServiceType = reader.GetString(6),
                    Month = reader.GetInt32(7),
                    Year = reader.GetInt32(8),
                    OldIndex = reader.GetDecimal(9),
                    NewIndex = reader.GetDecimal(10),
                    Consumption = reader.GetDecimal(11),
                    UnitPrice = reader.GetDecimal(12),
                    TotalAmount = reader.GetDecimal(13),
                    ReadingDate = reader.GetDateTime(14),
                    IsBilled = reader.GetBoolean(15),
                    RecordedByUserId = reader.IsDBNull(16) ? null : reader.GetInt32(16)
                });
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting utility readings for apartment {ApartmentId}", apartmentId);
        }

        return list;
    }

    public static bool UpsertReading(UtilityReadingDTO dto, SqlConnection? existingConnection = null, SqlTransaction? transaction = null)
    {
        EnsureSchema();
        bool ownsConnection = existingConnection == null;
        var connection = existingConnection ?? DatabaseHelper.CreateConnection();

        try
        {
            if (ownsConnection)
            {
                connection.Open();
            }

            const string sql = @"
IF EXISTS (
    SELECT 1 FROM dbo.UtilityReadings
    WHERE ApartmentId = @ApartmentId AND ServiceType = @ServiceType AND [Month] = @Month AND [Year] = @Year
)
BEGIN
    UPDATE dbo.UtilityReadings
    SET OldIndex = @OldIndex,
        NewIndex = @NewIndex,
        Consumption = @Consumption,
        UnitPrice = @UnitPrice,
        TotalAmount = @TotalAmount,
        ReadingDate = @ReadingDate,
        RecordedByUserId = @RecordedByUserId
    WHERE ApartmentId = @ApartmentId AND ServiceType = @ServiceType AND [Month] = @Month AND [Year] = @Year
      AND IsBilled = 0;
END
ELSE
BEGIN
    INSERT INTO dbo.UtilityReadings
        (ApartmentId, ServiceType, [Month], [Year], OldIndex, NewIndex, Consumption, UnitPrice, TotalAmount, ReadingDate, IsBilled, RecordedByUserId)
    VALUES
        (@ApartmentId, @ServiceType, @Month, @Year, @OldIndex, @NewIndex, @Consumption, @UnitPrice, @TotalAmount, @ReadingDate, 0, @RecordedByUserId);
END";

            using var command = new SqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("@ApartmentId", dto.ApartmentId);
            command.Parameters.AddWithValue("@ServiceType", dto.ServiceType);
            command.Parameters.AddWithValue("@Month", dto.Month);
            command.Parameters.AddWithValue("@Year", dto.Year);
            command.Parameters.AddWithValue("@OldIndex", dto.OldIndex);
            command.Parameters.AddWithValue("@NewIndex", dto.NewIndex);
            command.Parameters.AddWithValue("@Consumption", dto.Consumption);
            command.Parameters.AddWithValue("@UnitPrice", dto.UnitPrice);
            command.Parameters.AddWithValue("@TotalAmount", dto.TotalAmount);
            command.Parameters.AddWithValue("@ReadingDate", dto.ReadingDate);
            command.Parameters.AddWithValue("@RecordedByUserId", dto.RecordedByUserId.HasValue ? dto.RecordedByUserId.Value : DBNull.Value);

            command.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error upserting utility reading for Apartment {ApartmentId} {ServiceType} {Month}/{Year}",
                dto.ApartmentId, dto.ServiceType, dto.Month, dto.Year);
            return false;
        }
        finally
        {
            if (ownsConnection)
            {
                connection.Dispose();
            }
        }
    }

    public static List<UtilityReadingDTO> GetUnbilledReadingsForMonth(int month, int year)
    {
        EnsureSchema();
        var list = new List<UtilityReadingDTO>();

        const string sql = @"
SELECT Id, ApartmentId, ServiceType, [Month], [Year], OldIndex, NewIndex, Consumption, UnitPrice, TotalAmount, ReadingDate, IsBilled, RecordedByUserId
FROM dbo.UtilityReadings
WHERE [Month] = @Month AND [Year] = @Year AND IsBilled = 0;";

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@Month", month);
            command.Parameters.AddWithValue("@Year", year);
            connection.Open();
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new UtilityReadingDTO
                {
                    Id = reader.GetInt32(0),
                    ApartmentId = reader.GetInt32(1),
                    ServiceType = reader.GetString(2),
                    Month = reader.GetInt32(3),
                    Year = reader.GetInt32(4),
                    OldIndex = reader.GetDecimal(5),
                    NewIndex = reader.GetDecimal(6),
                    Consumption = reader.GetDecimal(7),
                    UnitPrice = reader.GetDecimal(8),
                    TotalAmount = reader.GetDecimal(9),
                    ReadingDate = reader.GetDateTime(10),
                    IsBilled = reader.GetBoolean(11),
                    RecordedByUserId = reader.IsDBNull(12) ? null : reader.GetInt32(12)
                });
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting unbilled utility readings for {Month}/{Year}", month, year);
        }

        return list;
    }

    /// <summary>
    /// Computes each apartment's average consumption from previous months (up to 6 prior readings) for anomaly comparison.
    /// </summary>
    public static Dictionary<int, decimal> GetPreviousAverageConsumption(int month, int year, string serviceType)
    {
        EnsureSchema();
        var map = new Dictionary<int, decimal>();

        const string sql = @"
WITH PriorReadings AS (
    SELECT
        ApartmentId,
        Consumption,
        ROW_NUMBER() OVER (PARTITION BY ApartmentId ORDER BY [Year] DESC, [Month] DESC) AS rn
    FROM dbo.UtilityReadings
    WHERE ServiceType = @ServiceType
      AND Consumption > 0
      AND ([Year] < @Year OR ([Year] = @Year AND [Month] < @Month))
)
SELECT ApartmentId, AVG(Consumption) AS AvgConsumption
FROM PriorReadings
WHERE rn <= 6
GROUP BY ApartmentId;";

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ServiceType", serviceType);
            command.Parameters.AddWithValue("@Month", month);
            command.Parameters.AddWithValue("@Year", year);
            connection.Open();
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                map[reader.GetInt32(0)] = Math.Round(reader.GetDecimal(1), 2, MidpointRounding.AwayFromZero);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error computing previous average consumption for {ServiceType} {Month}/{Year}", serviceType, month, year);
        }

        return map;
    }

    public static bool MarkReadingsAsBilled(IEnumerable<int> readingIds)
    {
        EnsureSchema();
        var ids = readingIds.Where(id => id > 0).Distinct().ToList();
        if (ids.Count == 0)
        {
            return true;
        }

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            foreach (int id in ids)
            {
                using var command = new SqlCommand("UPDATE dbo.UtilityReadings SET IsBilled = 1 WHERE Id = @Id", connection, transaction);
                command.Parameters.AddWithValue("@Id", id);
                command.ExecuteNonQuery();
            }

            transaction.Commit();
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error marking utility readings as billed");
            return false;
        }
    }

    /// <summary>
    /// Ensures a FeeType exists for Electricity/Water and inserts an InvoiceDetails line item.
    /// </summary>
    public static void AddUtilityInvoiceDetail(int invoiceId, string serviceType, decimal amount)
    {
        if (invoiceId <= 0 || amount <= 0)
        {
            return;
        }

        string feeName = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase)
            ? "Tiền nước sinh hoạt"
            : "Tiền điện sinh hoạt";
        string unit = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase) ? "m3" : "kWh";
        decimal defaultRate = GetDefaultUnitPrice(serviceType);

        const string sql = @"
DECLARE @FeeTypeID INT;
SELECT TOP 1 @FeeTypeID = FeeTypeID FROM dbo.FeeTypes WHERE FeeName = @FeeName;
IF @FeeTypeID IS NULL
BEGIN
    INSERT INTO dbo.FeeTypes (FeeName, UnitPrice, Unit, Description, IsActive, CreatedAt)
    VALUES (@FeeName, @DefaultRate, @Unit, N'Tự động tạo từ chỉ số điện nước', 1, GETDATE());
    SET @FeeTypeID = SCOPE_IDENTITY();
END;
INSERT INTO dbo.InvoiceDetails (InvoiceID, FeeTypeID, Amount, CreatedAt)
VALUES (@InvoiceID, @FeeTypeID, @Amount, GETDATE());";

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@FeeName", feeName);
            command.Parameters.AddWithValue("@DefaultRate", defaultRate);
            command.Parameters.AddWithValue("@Unit", unit);
            command.Parameters.AddWithValue("@InvoiceID", invoiceId);
            command.Parameters.AddWithValue("@Amount", amount);
            connection.Open();
            command.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not insert InvoiceDetails for Invoice {InvoiceID} {ServiceType}", invoiceId, serviceType);
        }
    }
}
