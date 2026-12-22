---
trigger: always_on
description: Enforce 3-layer architecture (GUI -> BLL -> DAL) and strong DTO typing in QLCC ApartmentManager.
---

# 3-Layer Architecture & Type Safety

1. **Strict Layer Boundaries**:
   - `GUI` (`ApartmentManager/GUI/**`) MUST only call `BLL` (`ApartmentManager/BLL/**`) and `Utilities/SessionManager` / `UserSession`. Never call `DAL` or `Microsoft.Data.SqlClient` directly from Forms or UI helpers.
   - `BLL` handles validation, business rules, RBAC checks, and exception catching; return `(bool success, string message, ...)` tuples or typed DTOs/lists rather than throwing raw SQL exceptions to the UI.
   - `DAL` (`ApartmentManager/DAL/**`) contains only database access logic; log errors via `Serilog.Log` and rethrow or propagate cleanly to `BLL`.

2. **Avoid `dynamic` and Duplicate UI Models**:
   - Do NOT introduce new `dynamic` return types or `List<dynamic>` in `BLL` or `DAL`. Prefer strongly-typed classes in `ApartmentManager/DTO/**`.
   - When modifying existing `BLL` methods that still return `dynamic`, migrate callers incrementally toward `DTO` types.
   - Do NOT add new local UI model classes in `FrmMainDashboard.cs` (such as `CanHo`, `CuDan`, `PhiDichVu`); bind grids and dialogs to `DTO` types or dedicated view models.

3. **Validation & Auditing**:
   - Reuse `ApartmentManager.Utilities.ValidationHelper` for phone, email, CCCD, and numeric checks.
   - Log sensitive state changes (login, user/role updates, payments, invoices, contracts) via `AuditLogDAL`.
