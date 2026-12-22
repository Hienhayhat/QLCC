---
name: qlcc-winforms-module
description: >-
  Use this skill when adding a new management module, dashboard tab, or CRUD dialog
  to the WinForms UI in QLCC ApartmentManager.
---

# QLCC WinForms Module Workflow

Follow this procedure when building or extending a UI module in `ApartmentManager/GUI`:

## 1. Design System & Partial Class Placement
- Inspect `ApartmentManager/GUI/Forms/ModernUi.cs` and `DashboardUi.cs` for existing card, button, badge, and DataGridView helpers.
- For a new dashboard section, create `ApartmentManager/GUI/Forms/MainDashboard/FrmMainDashboard.<Module>.cs` as `partial class FrmMainDashboard` and wire its navigation button in `FrmMainDashboard.Navigation.cs`.
- For standalone CRUD dialogs, place forms in `ApartmentManager/GUI/Forms/Frm<Module>Management.cs`.

## 2. Wire BLL & RBAC
- Call only `BLL` classes (never `DAL` directly).
- Gate create/edit/delete/export actions using `UserSession` and `RolePermissionDAL` permissions.
- Reuse `PaginationState` in `FrmMainDashboard` for large tables, and support search/filter reset.

## 3. Export Support (When Applicable)
- Use `ClosedXML` for Excel exports and `QuestPDF` for PDF reports (avoid adding new `itext7` usages).

## 4. Verify
- Build with `dotnet build QLCC/ApartmentManager.sln` to confirm `.resx` and partial class compilation succeed without warnings or designer errors.
