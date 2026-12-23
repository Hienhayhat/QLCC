using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ApartmentManager.BLL;

namespace ApartmentManager.GUI.Forms;

public partial class FrmMainDashboard
{
    private void RenderAlertsCenter()
    {
        var page = BeginPage("Cảnh báo & Nhắc hạn tự động", "Vận hành / Cảnh báo & Nhắc hạn");
        int w = PageWorkWidth();
        int y = 72;

        bool canScanOrEmail = !IsResident && !IsMaintenanceStaff &&
                              (HasAnyPermission("ManageInvoices", "ManageResidents", PermissionSystemConfiguration) || IsManager);

        var alerts = NotificationScannerService.GetRoleScopedAlerts(_session);

        // Top summary badges + actions
        var topCard = ModernUi.CardPanel(10);
        topCard.Location = new Point(18, y);
        topCard.Size = new Size(w, 108);
        page.Controls.Add(topCard);

        int invCount = alerts.Count(a => a.Category == "Invoices");
        int conCount = alerts.Count(a => a.Category == "Contracts");
        int mntCount = alerts.Count(a => a.Category == "Maintenance");
        int urgentCount = alerts.Count(a => a.Priority == "Urgent");

        var badgeSummary = ModernUi.Label(
            $"🔔 Tổng cảnh báo: {alerts.Count}   •   💳 Hóa đơn: {invCount}   •   📄 Hợp đồng (30 ngày): {conCount}   •   🔧 Bảo trì: {mntCount}   •   🔴 Khẩn / Quá hạn: {urgentCount}",
            9.6f, FontStyle.Bold, urgentCount > 0 ? ModernUi.Red : ModernUi.Heading);
        badgeSummary.SetBounds(16, 14, w - 32, 26);
        topCard.Controls.Add(badgeSummary);

        var categoryFilter = ModernUi.ComboBox(new[] { "Tất cả danh mục", "Hóa đơn", "Hợp đồng", "Bảo trì" }, 170);
        categoryFilter.Font = ModernUi.Font(9.2f);
        categoryFilter.SetBounds(16, 54, 170, 32);
        topCard.Controls.Add(categoryFilter);

        var priorityFilter = ModernUi.ComboBox(new[] { "Tất cả mức độ", "Quá hạn / Khẩn", "Sắp đến hạn" }, 165);
        priorityFilter.Font = ModernUi.Font(9.2f);
        priorityFilter.SetBounds(198, 54, 165, 32);
        topCard.Controls.Add(priorityFilter);

        var emailStatusLbl = ModernUi.Label("", 8.6f, FontStyle.Bold, ModernUi.AccentTitle);
        emailStatusLbl.AutoEllipsis = true;
        int statusRightLimit = w - 16;

        if (canScanOrEmail)
        {
            var sendOneBtn = ModernUi.Button("✉ Soạn / Gửi Email", ModernUi.Green, 152, 34);
            sendOneBtn.Location = new Point(w - 166, 52);
            sendOneBtn.Name = "btnSendOneAlert";
            topCard.Controls.Add(sendOneBtn);

            var bulkEmailBtn = ModernUi.Button("✉ Gửi Email hàng loạt", ModernUi.Orange, 186, 34);
            bulkEmailBtn.Location = new Point(sendOneBtn.Left - 196, 52);
            bulkEmailBtn.Click += async (_, _) =>
            {
                var emailTargets = alerts.Where(a => !string.IsNullOrWhiteSpace(a.RecipientEmail)).ToList();
                if (emailTargets.Count == 0)
                {
                    MessageBox.Show(this, "Không có cảnh báo nào có địa chỉ email cư dân.", "Gửi Email", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                bulkEmailBtn.Enabled = false;
                emailStatusLbl.Text = $"Đang gửi {emailTargets.Count} email nhắc hạn...";
                try
                {
                    var res = await EmailNotificationService.SendBulkAlertEmailsAsync(emailTargets, _session?.UserID);
                    emailStatusLbl.Text = res.Summary;
                    MessageBox.Show(this, res.Summary, "Gửi Email hàng loạt", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                finally
                {
                    if (!bulkEmailBtn.IsDisposed) bulkEmailBtn.Enabled = true;
                }
            };
            topCard.Controls.Add(bulkEmailBtn);

            var scanNowBtn = ModernUi.Button("⟳ Quét ngay", ModernUi.Blue, 130, 34);
            scanNowBtn.Location = new Point(bulkEmailBtn.Left - 140, 52);
            scanNowBtn.Click += (_, _) =>
            {
                var res = NotificationScannerService.ScanAndCreateDailyAlerts(_session?.UserID, force: true);
                UpdateHeaderNotificationBadge();
                MessageBox.Show(this,
                    $"Quét hoàn tất!\n• Hóa đơn: {res.InvoicesAlerts}\n• Hợp đồng: {res.ContractsAlerts}\n• Bảo trì: {res.MaintenanceAlerts}\n• Tạo mới {res.CreatedNotifications} thông báo hôm nay.",
                    "Quét cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RenderAlertsCenter();
            };
            topCard.Controls.Add(scanNowBtn);
            statusRightLimit = scanNowBtn.Left - 12;
        }

        int statusWidth = Math.Max(0, statusRightLimit - 376);
        emailStatusLbl.SetBounds(376, 58, statusWidth, 24);
        emailStatusLbl.Visible = statusWidth >= 40;
        topCard.Controls.Add(emailStatusLbl);

        y += 122;

        var listSection = ModernUi.Section("Danh sách cảnh báo (nhấp đúp để đi thẳng tới mục liên quan)", w, 510);
        listSection.Location = new Point(18, y);
        page.Controls.Add(listSection);

        var grid = ModernUi.Grid();
        grid.Location = new Point(14, 46);
        grid.Size = new Size(w - 28, 446);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mức độ", FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Danh mục", FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tiêu đề cảnh báo", FillWeight = 190 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nội dung chi tiết", FillWeight = 240 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Hạn / Lịch", FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Email nhận", FillWeight = 135 });
        listSection.Controls.Add(grid);

        List<SystemAlertItem> visibleAlerts = new();

        void BindAlerts()
        {
            string cat = categoryFilter.SelectedItem?.ToString() ?? "Tất cả danh mục";
            string pri = priorityFilter.SelectedItem?.ToString() ?? "Tất cả mức độ";

            visibleAlerts = alerts.Where(a =>
            {
                bool catOk = cat switch
                {
                    "Hóa đơn" => a.Category == "Invoices",
                    "Hợp đồng" => a.Category == "Contracts",
                    "Bảo trì" => a.Category == "Maintenance",
                    _ => true
                };
                bool priOk = pri switch
                {
                    "Quá hạn / Khẩn" => a.Priority == "Urgent",
                    "Sắp đến hạn" => a.Priority == "Upcoming",
                    _ => true
                };
                return catOk && priOk;
            }).ToList();

            grid.Rows.Clear();
            foreach (var a in visibleAlerts)
            {
                string priText = a.Priority == "Urgent" ? "🔴 Quá hạn/Khẩn" : "🟡 Sắp tới";
                string catText = a.Category switch
                {
                    "Invoices" => "Hóa đơn",
                    "Contracts" => "Hợp đồng",
                    _ => "Bảo trì"
                };
                int idx = grid.Rows.Add(
                    priText,
                    catText,
                    a.Title,
                    a.Message,
                    a.DueDate.HasValue ? a.DueDate.Value.ToString("dd/MM/yyyy") : "-",
                    string.IsNullOrWhiteSpace(a.RecipientEmail) ? "-" : a.RecipientEmail);
                grid.Rows[idx].Tag = a;
                grid.Rows[idx].Cells[0].Style.ForeColor = a.Priority == "Urgent" ? ModernUi.Red : ModernUi.Orange;
                grid.Rows[idx].Cells[0].Style.Font = ModernUi.Font(8.6f, FontStyle.Bold);
            }
        }

        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < grid.Rows.Count && grid.Rows[e.RowIndex].Tag is SystemAlertItem item)
            {
                Navigate(item.TargetPage);
            }
        };

        var singleBtn = topCard.Controls.Find("btnSendOneAlert", false).FirstOrDefault() as Button;
        if (singleBtn != null)
        {
            singleBtn.Click += (_, _) =>
            {
                if (grid.CurrentRow?.Tag is not SystemAlertItem selected)
                {
                    MessageBox.Show(this, "Vui lòng chọn một cảnh báo trong danh sách.", "Soạn Email nhắc hạn", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                ShowReminderEmailComposerDialog(selected, status => emailStatusLbl.Text = status);
            };
        }

        categoryFilter.SelectedIndexChanged += (_, _) => BindAlerts();
        priorityFilter.SelectedIndexChanged += (_, _) => BindAlerts();
        BindAlerts();
    }

    private void ShowReminderEmailComposerDialog(SystemAlertItem alert, Action<string>? onStatus = null)
    {
        string defaultSubject = alert.Category == "Contracts"
            ? $"[QLCC] Thông báo gia hạn hợp đồng {alert.ApartmentCode}"
            : $"[QLCC] Nhắc thanh toán phí căn hộ {alert.ApartmentCode}";

        string defaultHtml = alert.Category == "Contracts"
            ? EmailNotificationService.BuildContractRenewalHtml(alert.RecipientName, alert.ApartmentCode, alert.DueDate ?? DateTime.Today)
            : EmailNotificationService.BuildPaymentReminderHtml(alert.RecipientName, alert.ApartmentCode, alert.Amount, alert.DueDate ?? DateTime.Today, alert.Priority == "Urgent");

        using var dialog = new Form
        {
            Text = $"Soạn Email nhắc hạn — Căn {alert.ApartmentCode}",
            Size = new Size(760, 600),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = ModernUi.Surface,
            Font = ModernUi.Font(9.2f)
        };

        var card = ModernUi.CardPanel(12);
        card.Dock = DockStyle.Fill;
        card.Padding = new Padding(16);
        dialog.Controls.Add(card);

        var recipientLbl = ModernUi.Label(
            $"Người nhận: {alert.RecipientName} <{alert.RecipientEmail}>  •  Số dư: {alert.Amount:N0} VNĐ  •  Hạn: {(alert.DueDate.HasValue ? alert.DueDate.Value.ToString("dd/MM/yyyy") : "-")}",
            8.8f, FontStyle.Bold, alert.Priority == "Urgent" ? ModernUi.Red : ModernUi.Blue);
        recipientLbl.SetBounds(16, 12, 700, 22);
        recipientLbl.AutoEllipsis = true;
        card.Controls.Add(recipientLbl);

        var subjLbl = ModernUi.Label("Tiêu đề email", 8.6f, FontStyle.Bold, ModernUi.Text);
        subjLbl.SetBounds(16, 40, 120, 20);
        card.Controls.Add(subjLbl);

        var subjectInput = ModernUi.TextBox("Tiêu đề email...", 700);
        subjectInput.Text = defaultSubject;
        subjectInput.SetBounds(16, 62, 700, 30);
        card.Controls.Add(subjectInput);

        var bodyLbl = ModernUi.Label("Nội dung HTML (có thể chỉnh sửa hoặc nhấn 'Soạn bằng AI')", 8.6f, FontStyle.Bold, ModernUi.Text);
        bodyLbl.SetBounds(16, 100, 460, 20);
        card.Controls.Add(bodyLbl);

        var statusLbl = ModernUi.Label("", 8.4f, FontStyle.Bold, ModernUi.Purple);
        statusLbl.SetBounds(480, 100, 236, 20);
        statusLbl.TextAlign = ContentAlignment.MiddleRight;
        card.Controls.Add(statusLbl);

        var bodyInput = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = true,
            Location = new Point(16, 124),
            Size = new Size(700, 360),
            Font = new Font("Consolas", 9f),
            BackColor = Utilities.ThemeManager.InputBack,
            ForeColor = ModernUi.Text,
            Text = defaultHtml
        };
        card.Controls.Add(bodyInput);

        var draftAiBtn = ModernUi.Button("✨ Soạn bằng AI", ModernUi.Purple, 150, 36);
        draftAiBtn.Location = new Point(16, 498);
        draftAiBtn.Click += async (_, _) =>
        {
            draftAiBtn.Enabled = false;
            statusLbl.Text = "🤖 Gemini đang soạn email...";
            try
            {
                var drafted = await AiAssistantService.DraftReminderEmailHtmlAsync(alert);
                if (!drafted.Success)
                {
                    statusLbl.Text = "Không thể gọi AI";
                    MessageBox.Show(dialog, drafted.Error, "Soạn bằng AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(drafted.Subject))
                {
                    subjectInput.Text = drafted.Subject;
                }
                bodyInput.Text = drafted.HtmlBody;
                statusLbl.Text = "✓ Đã soạn xong bằng Gemini";
            }
            finally
            {
                if (!draftAiBtn.IsDisposed) draftAiBtn.Enabled = true;
            }
        };
        card.Controls.Add(draftAiBtn);

        var resetTplBtn = ModernUi.OutlineButton("Mẫu mặc định", 118, 36);
        resetTplBtn.Location = new Point(176, 498);
        resetTplBtn.Click += (_, _) =>
        {
            subjectInput.Text = defaultSubject;
            bodyInput.Text = defaultHtml;
            statusLbl.Text = "Đã khôi phục mẫu mặc định";
        };
        card.Controls.Add(resetTplBtn);

        var sendBtn = ModernUi.Button("✉ Gửi Email", ModernUi.Green, 130, 36);
        sendBtn.Location = new Point(482, 498);
        sendBtn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(alert.RecipientEmail))
            {
                MessageBox.Show(dialog, "Cảnh báo này chưa có địa chỉ email người nhận.", "Gửi Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            sendBtn.Enabled = false;
            statusLbl.Text = "Đang gửi SMTP...";
            try
            {
                var res = await EmailNotificationService.SendEmailAsync(
                    alert.RecipientEmail,
                    subjectInput.Text.Trim(),
                    bodyInput.Text,
                    _session?.UserID);

                onStatus?.Invoke(res.Message);
                statusLbl.Text = res.Success ? "✓ Đã gửi thành công" : "Gửi thất bại";
                MessageBox.Show(dialog, res.Message, "Gửi Email nhắc hạn", MessageBoxButtons.OK,
                    res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (res.Success)
                {
                    dialog.Close();
                }
            }
            finally
            {
                if (!sendBtn.IsDisposed) sendBtn.Enabled = true;
            }
        };
        card.Controls.Add(sendBtn);

        var closeBtn = ModernUi.OutlineButton("Đóng", 94, 36);
        closeBtn.Location = new Point(622, 498);
        closeBtn.Click += (_, _) => dialog.Close();
        card.Controls.Add(closeBtn);

        dialog.ShowDialog(this);
    }

    /// <summary>
    /// Compact clickable Alerts & Reminders widget for Dashboard headers.
    /// </summary>
    private Control CreateDashboardAlertsWidget(int width)
    {
        var alerts = NotificationScannerService.GetRoleScopedAlerts(_session);
        int inv = alerts.Count(a => a.Category == "Invoices");
        int con = alerts.Count(a => a.Category == "Contracts");
        int mnt = alerts.Count(a => a.Category == "Maintenance");
        int urgent = alerts.Count(a => a.Priority == "Urgent");

        var card = ModernUi.CardPanel(10);
        card.Size = new Size(width, 54);
        card.BorderColor = urgent > 0 ? ModernUi.Red : ModernUi.Orange;
        card.Cursor = Cursors.Hand;

        var summary = ModernUi.Label(
            $"🔔 Cảnh báo tự động:  💳 Hóa đơn ({inv})  •  📄 Hợp đồng ({con})  •  🔧 Bảo trì ({mnt})  •  🔴 Khẩn ({urgent})",
            9.2f, FontStyle.Bold, urgent > 0 ? ModernUi.Red : ModernUi.Navy);
        summary.SetBounds(16, 15, Math.Max(200, width - 170), 24);
        summary.AutoEllipsis = true;
        summary.Cursor = Cursors.Hand;
        summary.Click += (_, _) => Navigate("alerts");
        card.Controls.Add(summary);

        var openBtn = ModernUi.Button("Xem cảnh báo →", urgent > 0 ? ModernUi.Red : ModernUi.Orange, 134, 32);
        openBtn.Location = new Point(width - 148, 11);
        openBtn.Click += (_, _) => Navigate("alerts");
        card.Controls.Add(openBtn);

        card.Resize += (_, _) =>
        {
            summary.SetBounds(16, 15, Math.Max(160, card.Width - 170), 24);
            openBtn.Location = new Point(Math.Max(16, card.Width - 148), 11);
        };

        card.Click += (_, _) => Navigate("alerts");
        return card;
    }
}
