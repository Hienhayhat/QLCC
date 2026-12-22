---
trigger: glob
globs: "**/GUI/**/*.cs"
description: WinForms UI conventions, partial class structure, RBAC enforcement, and resource cleanup.
---

# WinForms UI Conventions

1. **Design System & Consistency**:
   - Reuse shared colors, fonts, spacing, and control builders from `ApartmentManager/GUI/Forms/ModernUi.cs` and `DashboardUi.cs`. Do not hardcode ad-hoc fonts or inconsistent palettes.
   - Keep `FrmMainDashboard` modular: place feature-specific UI and handlers in `ApartmentManager/GUI/Forms/MainDashboard/FrmMainDashboard.<Module>.cs` as `partial class FrmMainDashboard`.

2. **RBAC & Session Guard**:
   - Check user permissions via `RolePermissionDAL` / `UserSession` before enabling or executing admin/financial actions (create/edit/delete, approve users, record payments, export reports).

3. **WinForms Lifecycle & Responsiveness**:
   - Unsubscribe or dispose dynamically created `Timer`, `ContextMenuStrip`, `ToolTip`, and GDI+ objects (`Font`, `Brush`, `Pen`) when forms/controls close.
   - Wrap user-triggered actions in `try/catch`, show clear Vietnamese feedback messages, and log unexpected exceptions with `Serilog.Log`.
