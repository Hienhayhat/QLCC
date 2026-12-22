using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ApartmentManager.BLL;
using ApartmentManager.DAL;
using ApartmentManager.DTO;

namespace ApartmentManager.GUI.Forms;

public partial class FrmMainDashboard
{
    private void RenderBuildingMatrix()
    {
        if (!CanAccessPage("building-matrix"))
        {
            MessageBox.Show(this, "Bạn không có quyền xem sơ đồ tòa nhà.", "Phân quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Navigate("dashboard");
            return;
        }

        var page = BeginPage("Sơ đồ Căn hộ trực quan", "Quản lý / Sơ đồ căn hộ");
        int w = PageWorkWidth();
        int y = 72;

        int? residentApartmentId = null;
        if (IsResident && _session?.UserID > 0)
        {
            var res = ResidentDAL.GetResidentByUserID(_session.UserID);
            residentApartmentId = res?.ApartmentID;
        }

        var buildings = BuildingDAL.GetAllBuildings();

        // Toolbar card
        var toolbar = ModernUi.CardPanel(10);
        toolbar.Location = new Point(18, y);
        toolbar.Size = new Size(w, 108);
        page.Controls.Add(toolbar);

        var bldLabel = ModernUi.Label("Tòa nhà", 8.5f, FontStyle.Bold, ModernUi.Text);
        bldLabel.SetBounds(14, 10, 150, 18);
        toolbar.Controls.Add(bldLabel);

        var buildingCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = ModernUi.Font(9.2f), Enabled = !IsResident };
        buildingCombo.Items.Add(new UiComboItem("Tất cả tòa nhà", 0));
        foreach (var b in buildings)
        {
            buildingCombo.Items.Add(new UiComboItem(b.BuildingName, b.BuildingID));
        }
        buildingCombo.SelectedIndex = 0;
        buildingCombo.SetBounds(14, 30, 180, 30);
        toolbar.Controls.Add(buildingCombo);

        var statusLabel = ModernUi.Label("Trạng thái hiển thị", 8.5f, FontStyle.Bold, ModernUi.Text);
        statusLabel.SetBounds(206, 10, 160, 18);
        toolbar.Controls.Add(statusLabel);

        var statusCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = ModernUi.Font(9.2f), Enabled = !IsResident };
        statusCombo.Items.AddRange(new object[] { "Tất cả", "Đang ở", "Trống", "Cho thuê", "Nợ phí / Bảo trì" });
        statusCombo.SelectedIndex = IsMaintenanceStaff ? 4 : 0;
        statusCombo.SetBounds(206, 30, 165, 30);
        toolbar.Controls.Add(statusCombo);

        var searchLabel = ModernUi.Label("Tìm nhanh mã căn hộ / cư dân", 8.5f, FontStyle.Bold, ModernUi.Text);
        searchLabel.SetBounds(384, 10, 220, 18);
        toolbar.Controls.Add(searchLabel);

        var searchInput = ModernUi.TextBox("VD: A-0101...", 210);
        searchInput.SetBounds(384, 30, 210, 30);
        searchInput.Enabled = !IsResident;
        toolbar.Controls.Add(searchInput);

        var refreshBtn = ModernUi.Button("⟳ Làm mới", ModernUi.Blue, 114, 32);
        refreshBtn.Location = new Point(606, 29);
        toolbar.Controls.Add(refreshBtn);

        var countSummary = ModernUi.Label("", 8.8f, FontStyle.Bold, ModernUi.Blue);
        countSummary.SetBounds(732, 32, Math.Max(140, w - 748), 26);
        countSummary.TextAlign = ContentAlignment.MiddleRight;
        countSummary.AutoEllipsis = true;
        toolbar.Controls.Add(countSummary);

        // Color Legend row
        AddMatrixLegendChip(toolbar, "Đang ở", Color.FromArgb(34, 197, 94), 14, 72);
        AddMatrixLegendChip(toolbar, "Trống", Color.FromArgb(148, 163, 184), 118, 72);
        AddMatrixLegendChip(toolbar, "Cho thuê", Color.FromArgb(245, 158, 11), 210, 72);
        AddMatrixLegendChip(toolbar, "Nợ phí / Bảo trì (ưu tiên)", Color.FromArgb(239, 68, 68), 322, 72);
        var badgeHint = ModernUi.Label("💳 = Có hóa đơn chưa thanh toán   •   🔧 = Đang có bảo trì / phản ánh mở", 8.4f, FontStyle.Regular, ModernUi.Muted);
        badgeHint.SetBounds(545, 72, Math.Max(220, w - 560), 22);
        toolbar.Controls.Add(badgeHint);

        y += 122;

        var matrixHost = new Panel
        {
            Location = new Point(18, y),
            Size = new Size(w, 600),
            AutoSize = true,
            BackColor = Color.Transparent
        };
        page.Controls.Add(matrixHost);

        void RenderMatrixRows()
        {
            foreach (Control c in matrixHost.Controls.Cast<Control>().ToArray())
            {
                c.Dispose();
            }
            matrixHost.Controls.Clear();

            int bId = Convert.ToInt32((buildingCombo.SelectedItem as UiComboItem)?.Value ?? 0);
            var snapshot = BuildingMatrixDAL.GetMatrixSnapshot(
                bId > 0 ? bId : null,
                IsResident ? residentApartmentId : null);

            string statusFilter = statusCombo.SelectedItem?.ToString() ?? "Tất cả";
            string query = searchInput.Text.Trim();

            var filtered = snapshot.Where(c =>
            {
                if (!string.IsNullOrWhiteSpace(query) &&
                    !c.ApartmentCode.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !c.PrimaryResidentName.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                return statusFilter switch
                {
                    "Đang ở" => c.VisualCategory == "Occupied",
                    "Trống" => c.VisualCategory == "Vacant",
                    "Cho thuê" => c.VisualCategory == "Renting",
                    "Nợ phí / Bảo trì" => c.VisualCategory == "Alert",
                    _ => true
                };
            }).ToList();

            int alertCount = filtered.Count(c => c.VisualCategory == "Alert");
            countSummary.Text = $"{filtered.Count} căn hộ • {alertCount} cần chú ý (nợ/bảo trì)";

            if (filtered.Count == 0)
            {
                var emptyCard = ModernUi.CardPanel(10);
                emptyCard.Size = new Size(w, 90);
                var emptyLbl = ModernUi.Label("Không tìm thấy căn hộ nào phù hợp bộ lọc hiện tại.", 10f, FontStyle.Bold, ModernUi.Muted);
                emptyLbl.SetBounds(16, 28, w - 32, 30);
                emptyLbl.TextAlign = ContentAlignment.MiddleCenter;
                emptyCard.Controls.Add(emptyLbl);
                matrixHost.Controls.Add(emptyCard);
                return;
            }

            // Group by Building, then Floors descending (top floor to ground floor)
            int rowY = 0;
            foreach (var bGroup in filtered.GroupBy(c => c.BuildingName).OrderBy(g => g.Key))
            {
                var buildingHeader = ModernUi.Label($"🏢  {bGroup.Key} ({bGroup.Count()} căn)", 11f, FontStyle.Bold, ModernUi.Blue);
                buildingHeader.SetBounds(4, rowY, w - 8, 28);
                matrixHost.Controls.Add(buildingHeader);
                rowY += 32;

                foreach (var floorGroup in bGroup.GroupBy(c => c.FloorNumber).OrderByDescending(g => g.Key))
                {
                    var floorRow = ModernUi.CardPanel(10);
                    floorRow.Location = new Point(0, rowY);
                    floorRow.Width = w;
                    floorRow.Padding = new Padding(10);

                    var floorTag = ModernUi.Label($"Tầng {floorGroup.Key}", 9.5f, FontStyle.Bold, ModernUi.Navy);
                    floorTag.SetBounds(12, 12, 74, 64);
                    floorTag.TextAlign = ContentAlignment.MiddleCenter;
                    floorRow.Controls.Add(floorTag);

                    var cardsFlow = new FlowLayoutPanel
                    {
                        Location = new Point(92, 8),
                        Width = w - 108,
                        AutoSize = true,
                        WrapContents = true,
                        FlowDirection = FlowDirection.LeftToRight,
                        BackColor = Color.Transparent
                    };

                    foreach (var apt in floorGroup.OrderBy(a => a.ApartmentCode))
                    {
                        cardsFlow.Controls.Add(CreateMatrixApartmentCard(apt, () => ShowApartmentQuickViewModal(apt, RenderMatrixRows)));
                    }

                    floorRow.Controls.Add(cardsFlow);
                    floorRow.Height = Math.Max(92, cardsFlow.PreferredSize.Height + 20);
                    matrixHost.Controls.Add(floorRow);
                    rowY += floorRow.Height + 10;
                }

                rowY += 6;
            }
        }

        buildingCombo.SelectedIndexChanged += (_, _) => RenderMatrixRows();
        statusCombo.SelectedIndexChanged += (_, _) => RenderMatrixRows();
        searchInput.TextChanged += (_, _) => RenderMatrixRows();
        refreshBtn.Click += (_, _) => RenderMatrixRows();

        RenderMatrixRows();
    }

    private static void AddMatrixLegendChip(Control parent, string text, Color dotColor, int x, int y)
    {
        var dot = new CircleLabel
        {
            Text = "",
            CircleColor = dotColor,
            Size = new Size(12, 12),
            Location = new Point(x, y + 4)
        };
        parent.Controls.Add(dot);

        var lbl = ModernUi.Label(text, 8.4f, FontStyle.Bold, ModernUi.Text);
        lbl.SetBounds(x + 17, y, 185, 20);
        parent.Controls.Add(lbl);
    }

    private static RoundedPanel CreateMatrixApartmentCard(BuildingMatrixCardDTO apt, Action onClick)
    {
        (Color bg, Color border, Color accent, string statusShort) = apt.VisualCategory switch
        {
            "Alert" => (Color.FromArgb(254, 242, 242), Color.FromArgb(248, 113, 113), Color.FromArgb(220, 38, 38),
                apt.HasDebtAlert && apt.HasMaintenanceAlert ? "Nợ & Bảo trì" : apt.HasDebtAlert ? "Nợ phí" : "Bảo trì"),
            "Renting" => (Color.FromArgb(255, 251, 235), Color.FromArgb(251, 191, 36), Color.FromArgb(180, 83, 9), "Cho thuê"),
            "Occupied" => (Color.FromArgb(240, 253, 244), Color.FromArgb(74, 222, 128), Color.FromArgb(21, 128, 61), "Đang ở"),
            _ => (ModernUi.Card, ModernUi.Border, ModernUi.Muted, "Trống")
        };

        var card = new RoundedPanel
        {
            Radius = 10,
            Size = new Size(128, 76),
            Margin = new Padding(4),
            BackColor = bg,
            BorderColor = border,
            BorderThickness = apt.VisualCategory == "Alert" ? 2 : 1,
            Cursor = Cursors.Hand
        };

        var codeLbl = ModernUi.Label(apt.ApartmentCode, 10f, FontStyle.Bold, accent);
        codeLbl.SetBounds(8, 6, 76, 20);
        codeLbl.BackColor = Color.Transparent;
        codeLbl.Cursor = Cursors.Hand;
        card.Controls.Add(codeLbl);

        string badges = (apt.HasDebtAlert ? "💳" : "") + (apt.HasMaintenanceAlert ? "🔧" : "");
        if (!string.IsNullOrEmpty(badges))
        {
            var badgeLbl = ModernUi.Label(badges, 8.5f, FontStyle.Bold, accent);
            badgeLbl.SetBounds(80, 5, 42, 20);
            badgeLbl.TextAlign = ContentAlignment.MiddleRight;
            badgeLbl.BackColor = Color.Transparent;
            badgeLbl.Cursor = Cursors.Hand;
            card.Controls.Add(badgeLbl);
            badgeLbl.Click += (_, _) => onClick();
        }

        var statusLbl = ModernUi.Label(statusShort, 8f, FontStyle.Bold, accent);
        statusLbl.SetBounds(8, 28, 112, 18);
        statusLbl.BackColor = Color.Transparent;
        statusLbl.Cursor = Cursors.Hand;
        card.Controls.Add(statusLbl);

        var subText = !string.IsNullOrWhiteSpace(apt.PrimaryResidentName)
            ? apt.PrimaryResidentName
            : $"{apt.Area:0.#} m²";
        var subLbl = ModernUi.Label(subText, 7.6f, FontStyle.Regular, ModernUi.Muted);
        subLbl.SetBounds(8, 48, 112, 18);
        subLbl.AutoEllipsis = true;
        subLbl.BackColor = Color.Transparent;
        subLbl.Cursor = Cursors.Hand;
        card.Controls.Add(subLbl);

        card.Click += (_, _) => onClick();
        codeLbl.Click += (_, _) => onClick();
        statusLbl.Click += (_, _) => onClick();
        subLbl.Click += (_, _) => onClick();

        return card;
    }

    private void ShowApartmentQuickViewModal(BuildingMatrixCardDTO apt, Action onUpdated)
    {
        using var dialog = new Form
        {
            Text = $"Chi tiết nhanh căn hộ {apt.ApartmentCode}",
            Size = new Size(560, 580),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = ModernUi.Surface,
            Font = ModernUi.Font(9.2f)
        };

        var card = ModernUi.CardPanel(12);
        card.Dock = DockStyle.Fill;
        card.Padding = new Padding(18);
        dialog.Controls.Add(card);

        var title = ModernUi.Label($"🏢  Căn hộ {apt.ApartmentCode} — {apt.BuildingName} (Tầng {apt.FloorNumber})", 12f, FontStyle.Bold, ModernUi.Blue);
        title.SetBounds(16, 14, 500, 26);
        card.Controls.Add(title);

        int y = 48;
        void AddInfoRow(string label, string value, Color? valueColor = null)
        {
            var lbl = ModernUi.Label(label, 8.6f, FontStyle.Bold, ModernUi.Muted);
            lbl.SetBounds(16, y, 165, 22);
            card.Controls.Add(lbl);

            var val = ModernUi.Label(string.IsNullOrWhiteSpace(value) ? "-" : value, 9f, FontStyle.Bold, valueColor ?? ModernUi.Text);
            val.SetBounds(185, y, 330, 22);
            val.AutoEllipsis = true;
            card.Controls.Add(val);
            y += 28;
        }

        AddInfoRow("Diện tích / Loại", $"{apt.Area:0.#} m²  •  {Display(apt.ApartmentType, "Tiêu chuẩn")}");
        AddInfoRow("Trạng thái căn hộ", ViStatus(apt.Status));
        AddInfoRow("Chủ hộ / Cư dân", $"{Display(apt.PrimaryResidentName, "Chưa có cư dân")} ({apt.HouseholdCount} nhân khẩu)");
        AddInfoRow("Liên hệ", $"{Display(apt.PrimaryResidentPhone, "-")}  •  {Display(apt.PrimaryResidentEmail, "-")}");
        AddInfoRow("Hợp đồng hiệu lực", apt.ContractSummary);
        AddInfoRow("Phương tiện đã đăng ký", apt.Vehicles.Count > 0 ? string.Join(", ", apt.Vehicles.Take(3)) : "Không có phương tiện");
        AddInfoRow("Hóa đơn chưa thanh toán",
            apt.UnpaidInvoiceCount > 0
                ? $"{apt.UnpaidInvoiceCount} hóa đơn ({apt.TotalUnpaidDebt:N0} VNĐ, {apt.OverdueInvoiceCount} quá hạn)"
                : "Không có công nợ",
            apt.HasDebtAlert ? ModernUi.Red : ModernUi.Green);

        var maintTitle = ModernUi.Label($"Bảo trì / Phản ánh đang mở ({apt.OpenMaintenanceCount})", 8.8f, FontStyle.Bold, apt.HasMaintenanceAlert ? ModernUi.Red : ModernUi.Navy);
        maintTitle.SetBounds(16, y + 4, 490, 20);
        card.Controls.Add(maintTitle);
        y += 26;

        var maintBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Location = new Point(16, y),
            Size = new Size(500, 96),
            Font = ModernUi.Font(8.8f),
            BackColor = ModernUi.Surface,
            ForeColor = ModernUi.Text,
            Text = apt.OpenMaintenanceItems.Count > 0
                ? string.Join(Environment.NewLine, apt.OpenMaintenanceItems)
                : "Không có phiếu bảo trì hoặc phản ánh đang mở."
        };
        card.Controls.Add(maintBox);
        y += 110;

        // Role-appropriate quick actions
        var actionFlow = new FlowLayoutPanel
        {
            Location = new Point(16, y),
            Size = new Size(500, 90),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent
        };
        card.Controls.Add(actionFlow);

        if (IsResident)
        {
            var btnMyInv = ModernUi.Button("Xem hóa đơn của tôi", ModernUi.Blue, 165, 34);
            btnMyInv.Click += (_, _) => { dialog.Close(); Navigate("my-invoices"); };
            actionFlow.Controls.Add(btnMyInv);

            var btnMyUtil = ModernUi.OutlineButton("Xem điện nước", 130, 34);
            btnMyUtil.Click += (_, _) => { dialog.Close(); Navigate("utilities"); };
            actionFlow.Controls.Add(btnMyUtil);
        }
        else
        {
            if (HasAnyPermission("ManageInvoices", "ManageFeeTypes"))
            {
                var btnInv = ModernUi.Button("Xem hóa đơn", ModernUi.Blue, 125, 34);
                btnInv.Click += (_, _) => { dialog.Close(); Navigate("invoices"); };
                actionFlow.Controls.Add(btnInv);
            }

            if (HasAnyPermission("ManageAssets", "ManageComplaints"))
            {
                var btnMaint = ModernUi.Button("Tạo phiếu bảo trì", ModernUi.Orange, 145, 34);
                btnMaint.Click += (_, _) =>
                {
                    if (ShowQuickMaintenanceTicketDialog(apt))
                    {
                        dialog.Close();
                        onUpdated();
                    }
                };
                actionFlow.Controls.Add(btnMaint);
            }

            if (HasPermission("ManageApartments"))
            {
                var btnStatus = ModernUi.Button("Cập nhật trạng thái", ModernUi.Teal, 155, 34);
                btnStatus.Click += (_, _) =>
                {
                    if (ShowQuickApartmentStatusDialog(apt))
                    {
                        dialog.Close();
                        onUpdated();
                    }
                };
                actionFlow.Controls.Add(btnStatus);
            }
        }

        var btnClose = ModernUi.OutlineButton("Đóng", 90, 34);
        btnClose.Click += (_, _) => dialog.Close();
        actionFlow.Controls.Add(btnClose);

        dialog.ShowDialog(this);
    }

    private bool ShowQuickApartmentStatusDialog(BuildingMatrixCardDTO apt)
    {
        using var dlg = new Form
        {
            Text = $"Cập nhật trạng thái — {apt.ApartmentCode}",
            Size = new Size(340, 190),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = ModernUi.Surface
        };

        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = ModernUi.Font(9.5f) };
        combo.Items.AddRange(new object[]
        {
            new UiComboItem("Trống (Empty)", "Empty"),
            new UiComboItem("Đang ở (Occupied)", "Occupied"),
            new UiComboItem("Cho thuê (Renting)", "Renting"),
            new UiComboItem("Bảo trì (Maintenance)", "Maintenance")
        });
        combo.SelectedIndex = 0;
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is UiComboItem it && string.Equals(it.Value?.ToString(), apt.Status, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                break;
            }
        }
        combo.SetBounds(20, 24, 284, 32);
        dlg.Controls.Add(combo);

        bool updated = false;
        var saveBtn = ModernUi.Button("Lưu", ModernUi.Green, 100, 34);
        saveBtn.Location = new Point(204, 84);
        saveBtn.Click += (_, _) =>
        {
            string newStatus = (combo.SelectedItem as UiComboItem)?.Value?.ToString() ?? "Empty";
            var res = ApartmentBLL.UpdateApartmentStatus(apt.ApartmentID, newStatus);
            if (!res.Success)
            {
                MessageBox.Show(dlg, res.Message, "Cập nhật trạng thái", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            AuditLogDAL.LogAction(_session?.UserID, "UpdateApartmentStatus", "Apartments", apt.ApartmentID, $"Căn {apt.ApartmentCode} -> {newStatus}");
            updated = true;
            dlg.Close();
        };
        dlg.Controls.Add(saveBtn);

        var cancelBtn = ModernUi.OutlineButton("Hủy", 90, 34);
        cancelBtn.Location = new Point(104, 84);
        cancelBtn.Click += (_, _) => dlg.Close();
        dlg.Controls.Add(cancelBtn);

        dlg.ShowDialog(this);
        return updated;
    }

    private bool ShowQuickMaintenanceTicketDialog(BuildingMatrixCardDTO apt)
    {
        using var dlg = new Form
        {
            Text = $"Tạo phiếu bảo trì — {apt.ApartmentCode}",
            Size = new Size(420, 290),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = ModernUi.Surface
        };

        var titleLbl = ModernUi.Label("Nội dung sự cố / bảo trì", 8.8f, FontStyle.Bold, ModernUi.Text);
        titleLbl.SetBounds(18, 16, 360, 20);
        dlg.Controls.Add(titleLbl);

        var titleInput = ModernUi.TextBox($"Bảo trì căn hộ {apt.ApartmentCode}", 364);
        titleInput.Text = $"Bảo trì kỹ thuật căn {apt.ApartmentCode}";
        titleInput.SetBounds(18, 38, 364, 30);
        dlg.Controls.Add(titleInput);

        var descLbl = ModernUi.Label("Chi tiết ghi chú", 8.8f, FontStyle.Bold, ModernUi.Text);
        descLbl.SetBounds(18, 78, 360, 20);
        dlg.Controls.Add(descLbl);

        var descInput = new TextBox { Multiline = true, Location = new Point(18, 100), Size = new Size(364, 72), Font = ModernUi.Font(9f) };
        dlg.Controls.Add(descInput);

        bool created = false;
        var createBtn = ModernUi.Button("Tạo phiếu", ModernUi.Orange, 120, 34);
        createBtn.Location = new Point(262, 190);
        createBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(titleInput.Text))
            {
                MessageBox.Show(dlg, "Vui lòng nhập nội dung bảo trì.", "Bảo trì", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var residents = ResidentDAL.GetResidentsByApartment(apt.ApartmentID);
            int residentId = residents.FirstOrDefault()?.ResidentID ?? 0;
            if (residentId > 0)
            {
                ComplaintDAL.CreateComplaint(apt.ApartmentID, residentId, titleInput.Text.Trim(), descInput.Text.Trim(), "Bảo trì", "High");
            }
            else
            {
                ApartmentBLL.UpdateApartmentStatus(apt.ApartmentID, "Maintenance");
            }

            AuditLogDAL.LogAction(_session?.UserID, "CreateMaintenanceTicket", "Apartments", apt.ApartmentID, titleInput.Text.Trim());
            created = true;
            dlg.Close();
        };
        dlg.Controls.Add(createBtn);

        var cancelBtn = ModernUi.OutlineButton("Hủy", 90, 34);
        cancelBtn.Location = new Point(162, 190);
        cancelBtn.Click += (_, _) => dlg.Close();
        dlg.Controls.Add(cancelBtn);

        dlg.ShowDialog(this);
        return created;
    }
}
