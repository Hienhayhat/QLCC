---
trigger: glob
globs: "**/DAL/*.cs,**/Database/*.sql"
description: Enforce parameterized SQL queries, resource disposal, and schema synchronization across DAL and Database scripts.
---

# DAL & SQL Server Safety

1. **100% Parameterized Queries**:
   - Never concatenate user input or variables into SQL strings. Always use `SqlParameter` (`AddWithValue` only when type is unambiguous, prefer explicit `SqlDbType` for strings/decimals/dates) or Dapper anonymous parameters.

2. **Connection & Transaction Lifecycle**:
   - Always obtain connections via `DatabaseHelper.CreateConnection()` and wrap `SqlConnection`, `SqlCommand`, `SqlDataReader`, and `SqlTransaction` in `using` blocks.
   - Multi-table writes (e.g., invoice + details, payment + invoice status update) MUST run inside a `SqlTransaction` with explicit `Commit()` / `Rollback()`.

3. **Database Schema Synchronization**:
   - Schema scripts live in `QLCC/Database/` (`01_CreateTables.sql` through `06_AddFinancialCore.sql`).
   - Any new table, column, index, or constraint MUST be added as a new numbered, idempotent migration script (`07_*.sql`, etc.) in `QLCC/Database/` using `IF OBJECT_ID(...) IS NULL` / `COL_LENGTH(...) IS NULL` guards.
   - Keep `DTO` properties and `DAL` column mappings 100% aligned with the SQL schema (explicitly handle `DBNull.Value` for nullable columns).
