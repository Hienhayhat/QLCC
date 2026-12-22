---
name: qlcc-db-migration
description: >-
  Use this skill when adding or modifying SQL Server tables, columns, indexes,
  or seed data in QLCC ApartmentManagerDB and synchronizing DTO, DAL, and BLL layers.
---

# QLCC Database Migration Workflow

Follow these steps whenever changing the `ApartmentManagerDB` schema:

## 1. Inspect Existing Schema
- Check `QLCC/Database/01_CreateTables.sql` through `06_AddFinancialCore.sql` to find the highest script number and verify existing table/column names.
- Never modify `01_CreateTables.sql` in place for incremental changes unless doing a full schema reset; create a new numbered script (e.g., `07_<feature>.sql`).

## 2. Write Idempotent SQL Migration
- Wrap DDL statements with existence checks (`IF OBJECT_ID(N'dbo.TableName', N'U') IS NULL`, `IF COL_LENGTH(N'dbo.TableName', N'ColumnName') IS NULL`).
- Include foreign keys, default constraints (`DF_...`), and indexes (`IX_...` / `UX_...`) matching naming conventions in `01_CreateTables.sql`.
- If the script is needed for fresh setup, check `QLCC/Database/Import-SqlExpress.ps1` and ensure it executes the new script in order.

## 3. Sync C# Layers
1. **DTO**: Add/update properties in `QLCC/ApartmentManager/DTO/*.cs` matching exact SQL types and nullability.
2. **DAL**: Update `QLCC/ApartmentManager/DAL/*DAL.cs` with parameterized queries, explicit `DBNull.Value` handling, and `using` blocks.
3. **BLL**: Update validation and business rules in `QLCC/ApartmentManager/BLL/*BLL.cs`.

## 4. Verify
- Run `QLCC/Database/03_VerifySetup.sql` (or `Import-SqlExpress.ps1`) against SQL Express if available.
- Build the solution: `dotnet build QLCC/ApartmentManager.sln`.
