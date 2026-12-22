-- =====================================================
-- APARTMENT MANAGER - PHASE 1: UTILITY READINGS TABLE
-- Idempotent migration for Electricity & Water meter readings
-- =====================================================

USE ApartmentManagerDB;
GO

SET NOCOUNT ON;
GO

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
        CONSTRAINT FK_UtilityReadings_Users FOREIGN KEY (RecordedByUserId) REFERENCES dbo.Users(UserID),
        CONSTRAINT CK_UtilityReadings_ServiceType CHECK (ServiceType IN (N'Electricity', N'Water')),
        CONSTRAINT CK_UtilityReadings_Month CHECK ([Month] BETWEEN 1 AND 12),
        CONSTRAINT CK_UtilityReadings_Indices CHECK (NewIndex >= OldIndex AND OldIndex >= 0)
    );

    CREATE UNIQUE INDEX UX_UtilityReadings_Apt_Type_Period
        ON dbo.UtilityReadings(ApartmentId, ServiceType, [Month], [Year]);

    CREATE INDEX IX_UtilityReadings_Period_Billed
        ON dbo.UtilityReadings([Year], [Month], IsBilled);
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SystemConfig WHERE ConfigKey = N'ElectricityUnitPrice')
BEGIN
    INSERT INTO dbo.SystemConfig (ConfigKey, ConfigValue, Description, UpdatedAt)
    VALUES (N'ElectricityUnitPrice', N'3500', N'Đơn giá điện mặc định (VNĐ/kWh)', GETDATE());
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SystemConfig WHERE ConfigKey = N'WaterUnitPrice')
BEGIN
    INSERT INTO dbo.SystemConfig (ConfigKey, ConfigValue, Description, UpdatedAt)
    VALUES (N'WaterUnitPrice', N'15000', N'Đơn giá nước mặc định (VNĐ/m3)', GETDATE());
END
GO
