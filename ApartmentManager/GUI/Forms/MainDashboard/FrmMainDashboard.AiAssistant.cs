using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ApartmentManager.BLL;
using ApartmentManager.DAL;
using ApartmentManager.Utilities;

namespace ApartmentManager.GUI.Forms;

public partial class FrmMainDashboard
{
    private Button? _aiFloatToggleBtn;
    private RoundedPanel? _aiChatDrawer;
    private RichTextBox? _aiChatHistoryBox;
    private TextBox? _aiChatInputBox;
    private Button? _aiChatSendBtn;
    private bool _aiChatExpanded;

    /// <summary>
    /// Attaches a spacious, modern, floating RBAC-aware AI Assistant panel to the main dashboard.
    /// Automatically respects Light/Dark mode and strict role-scoped data visibility.
    /// </summary>
    private void BuildFloatingAiAssistantWidget()
    {
        if (_aiFloatToggleBtn is { IsDisposed: false })
        {
            Controls.Remove(_aiFloatToggleBtn);
            _aiFloatToggleBtn.Dispose();
        }

        if (_aiChatDrawer is { IsDisposed: false })
        {
            Controls.Remove(_aiChatDrawer);
            _aiChatDrawer.Dispose();
        }

        var (scopeLabel, _) = AiAssistantService.BuildRoleScopedContext(_session);
        Color accentPrimary = Color.FromArgb(109, 40, 217);
        Color accentSecondary = Color.FromArgb(79, 70, 229);

        // Sleek pill floating toggle button
        _aiFloatToggleBtn = ModernUi.Button("🤖  Trợ lý AI", accentPrimary, 148, 44);
        _aiFloatToggleBtn.Font = ModernUi.Font(9.8f, FontStyle.Bold);
        _aiFloatToggleBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        ModernUi.ApplyRoundedRegion(_aiFloatToggleBtn, 21);
        _aiFloatToggleBtn.SizeChanged += (_, _) => ModernUi.ApplyRoundedRegion(_aiFloatToggleBtn, 21);
        _aiFloatToggleBtn.Click += (_, _) => ToggleAiChatDrawer();
        Controls.Add(_aiFloatToggleBtn);

        const int drawerW = 480;
        const int drawerH = 580;

        _aiChatDrawer = new RoundedPanel
        {
            Radius = 16,
            Size = new Size(drawerW, drawerH),
            BackColor = ModernUi.Card,
            BorderColor = ThemeManager.IsDarkMode ? Color.FromArgb(124, 58, 237) : Color.FromArgb(196, 181, 253),
            BorderThickness = 2,
            Visible = _aiChatExpanded,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };

        // Gradient header
        var header = new GradientPanel
        {
            Location = new Point(2, 2),
            Size = new Size(drawerW - 4, 66),
            StartColor = accentPrimary,
            EndColor = accentSecondary,
            GradientMode = LinearGradientMode.Horizontal
        };

        var avatarCircle = new CircleLabel
        {
            Text = "AI",
            CircleColor = Color.FromArgb(45, 255, 255, 255),
            ForeColor = Color.White,
            Font = ModernUi.Font(10f, FontStyle.Bold),
            Size = new Size(38, 38),
            Location = new Point(14, 14),
            TextAlign = ContentAlignment.MiddleCenter
        };
        header.Controls.Add(avatarCircle);

        var titleLbl = ModernUi.Label("Trợ lý AI Quản Lý Chung Cư", 11f, FontStyle.Bold, Color.White);
        titleLbl.SetBounds(62, 10, 310, 24);
        titleLbl.BackColor = Color.Transparent;
        header.Controls.Add(titleLbl);

        var scopeLbl = ModernUi.Label(scopeLabel, 8.2f, FontStyle.Regular, Color.FromArgb(233, 213, 255));
        scopeLbl.SetBounds(62, 36, 320, 20);
        scopeLbl.AutoEllipsis = true;
        scopeLbl.BackColor = Color.Transparent;
        header.Controls.Add(scopeLbl);

        var clearBtn = new Button
        {
            Text = "⟳",
            Size = new Size(32, 32),
            Location = new Point(drawerW - 82, 16),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(233, 213, 255),
            Font = ModernUi.Font(11f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        clearBtn.FlatAppearance.BorderSize = 0;
        clearBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, 255, 255, 255);
        clearBtn.Click += (_, _) =>
        {
            if (_aiChatHistoryBox is { IsDisposed: false })
            {
                _aiChatHistoryBox.Clear();
                AppendAiChatLine("Trợ lý AI", $"Đã làm mới cuộc trò chuyện. Hãy đặt câu hỏi trong {scopeLabel.ToLowerInvariant()}.", accentPrimary);
            }
        };
        header.Controls.Add(clearBtn);

        var collapseBtn = new Button
        {
            Text = "✕",
            Size = new Size(32, 32),
            Location = new Point(drawerW - 44, 16),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = Color.White,
            Font = ModernUi.Font(10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        collapseBtn.FlatAppearance.BorderSize = 0;
        collapseBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, 255, 255, 255);
        collapseBtn.Click += (_, _) => ToggleAiChatDrawer(false);
        header.Controls.Add(collapseBtn);
        _aiChatDrawer.Controls.Add(header);

        // Quick suggestion chips (auto-sized so text is NEVER clipped, clean wrap, no scrollbar)
        var chipTitle = ModernUi.Label("Gợi ý câu hỏi nhanh:", 8.2f, FontStyle.Bold, ModernUi.Muted);
        chipTitle.SetBounds(16, 74, drawerW - 32, 18);
        _aiChatDrawer.Controls.Add(chipTitle);

        var chipBar = new FlowLayoutPanel
        {
            Location = new Point(14, 94),
            Size = new Size(drawerW - 28, 70),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoScroll = false,
            BackColor = Color.Transparent
        };

        string[] quickPrompts = IsResident
            ? new[] { "Tóm tắt hóa đơn của tôi", "Điện nước tháng này", "Hợp đồng khi nào hết hạn?" }
            : IsMaintenanceStaff
                ? new[] { "Lịch bảo trì nào ưu tiên nhất?", "Danh sách bảo trì quá hạn" }
                : new[] { "Tóm tắt công nợ & cảnh báo", "Hợp đồng sắp hết hạn", "Lịch bảo trì cần xử lý" };

        Color chipBg = ThemeManager.IsDarkMode ? Color.FromArgb(55, 48, 84) : Color.FromArgb(245, 243, 255);
        Color chipFg = ThemeManager.IsDarkMode ? Color.FromArgb(221, 214, 254) : Color.FromArgb(91, 33, 182);

        foreach (string prompt in quickPrompts)
        {
            var chipFont = ModernUi.Font(8.4f, FontStyle.Bold);
            int measuredW = TextRenderer.MeasureText(prompt, chipFont).Width + 24;
            int chipW = Math.Min(drawerW - 40, Math.Max(130, measuredW));

            var chip = ModernUi.Button(prompt, chipBg, chipW, 28);
            chip.ForeColor = chipFg;
            chip.Font = chipFont;
            chip.FlatAppearance.MouseOverBackColor = ThemeManager.IsDarkMode ? Color.FromArgb(76, 29, 149) : Color.FromArgb(233, 213, 255);
            chip.Margin = new Padding(0, 2, 8, 6);
            ModernUi.ApplyRoundedRegion(chip, 13);
            chip.SizeChanged += (_, _) => ModernUi.ApplyRoundedRegion(chip, 13);
            chip.Click += async (_, _) =>
            {
                if (_aiChatInputBox != null)
                {
                    _aiChatInputBox.Text = prompt;
                    await SendAiChatQuestionAsync();
                }
            };
            chipBar.Controls.Add(chip);
        }
        _aiChatDrawer.Controls.Add(chipBar);

        // Chat history container
        var historyContainer = new RoundedPanel
        {
            Radius = 12,
            Location = new Point(14, 168),
            Size = new Size(drawerW - 28, 340),
            BackColor = ModernUi.Surface,
            BorderColor = ModernUi.Border,
            Padding = new Padding(10)
        };

        _aiChatHistoryBox = new RichTextBox
        {
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            BackColor = ModernUi.Surface,
            ForeColor = ModernUi.Text,
            Font = ModernUi.Font(9.5f),
            DetectUrls = true
        };
        historyContainer.Controls.Add(_aiChatHistoryBox);
        _aiChatDrawer.Controls.Add(historyContainer);

        AppendAiChatLine(
            "Trợ lý AI",
            $"Xin chào {CurrentDisplayName()}! Tôi sẵn sàng hỗ trợ tra cứu dữ liệu trong {scopeLabel.ToLowerInvariant()}. Hãy chọn gợi ý ở trên hoặc nhập câu hỏi bên dưới.",
            accentPrimary);

        // Modern rounded input bar at bottom
        var inputWrap = new RoundedPanel
        {
            Radius = 10,
            Location = new Point(14, 520),
            Size = new Size(drawerW - 122, 42),
            BackColor = ThemeManager.InputBack,
            BorderColor = ModernUi.Border,
            Padding = new Padding(10, 9, 10, 6)
        };

        _aiChatInputBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = ModernUi.Font(9.6f),
            BackColor = ThemeManager.InputBack,
            ForeColor = ModernUi.Text,
            PlaceholderText = "Nhập câu hỏi cho Trợ lý AI..."
        };
        _aiChatInputBox.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                await SendAiChatQuestionAsync();
            }
        };
        inputWrap.Controls.Add(_aiChatInputBox);
        _aiChatDrawer.Controls.Add(inputWrap);

        _aiChatSendBtn = ModernUi.Button("Gửi ➤", accentPrimary, 88, 42);
        _aiChatSendBtn.Font = ModernUi.Font(9.5f, FontStyle.Bold);
        _aiChatSendBtn.Location = new Point(drawerW - 102, 520);
        ModernUi.ApplyRoundedRegion(_aiChatSendBtn, 10);
        _aiChatSendBtn.Click += async (_, _) => await SendAiChatQuestionAsync();
        _aiChatDrawer.Controls.Add(_aiChatSendBtn);

        Controls.Add(_aiChatDrawer);
        PositionFloatingAiWidget();
        _aiFloatToggleBtn.BringToFront();
        _aiChatDrawer.BringToFront();

        Resize -= OnMainFormResizeForAiWidget;
        Resize += OnMainFormResizeForAiWidget;
    }

    private void OnMainFormResizeForAiWidget(object? sender, EventArgs e)
    {
        PositionFloatingAiWidget();
    }

    private void PositionFloatingAiWidget()
    {
        if (_aiFloatToggleBtn is { IsDisposed: false })
        {
            _aiFloatToggleBtn.Location = new Point(
                Math.Max(16, ClientSize.Width - _aiFloatToggleBtn.Width - 22),
                Math.Max(80, ClientSize.Height - FooterHeight - _aiFloatToggleBtn.Height - 14));
        }

        if (_aiChatDrawer is { IsDisposed: false })
        {
            _aiChatDrawer.Location = new Point(
                Math.Max(16, ClientSize.Width - _aiChatDrawer.Width - 22),
                Math.Max(74, ClientSize.Height - FooterHeight - _aiChatDrawer.Height - 66));
        }
    }

    private void ToggleAiChatDrawer(bool? explicitState = null)
    {
        _aiChatExpanded = explicitState ?? !_aiChatExpanded;
        if (_aiChatDrawer is { IsDisposed: false })
        {
            _aiChatDrawer.Visible = _aiChatExpanded;
            PositionFloatingAiWidget();
            if (_aiChatExpanded)
            {
                _aiChatDrawer.BringToFront();
                _aiChatInputBox?.Focus();
            }
        }
    }

    private void AppendAiChatLine(string senderName, string message, Color senderColor)
    {
        if (_aiChatHistoryBox is not { IsDisposed: false }) return;

        _aiChatHistoryBox.SelectionStart = _aiChatHistoryBox.TextLength;
        _aiChatHistoryBox.SelectionLength = 0;
        _aiChatHistoryBox.SelectionColor = senderColor;
        _aiChatHistoryBox.SelectionFont = ModernUi.Font(9f, FontStyle.Bold);
        _aiChatHistoryBox.AppendText($"{senderName} ");

        _aiChatHistoryBox.SelectionColor = ModernUi.Muted;
        _aiChatHistoryBox.SelectionFont = ModernUi.Font(7.8f, FontStyle.Regular);
        _aiChatHistoryBox.AppendText($"({DateTime.Now:HH:mm})\n");

        _aiChatHistoryBox.SelectionColor = ModernUi.Text;
        _aiChatHistoryBox.SelectionFont = ModernUi.Font(9.5f, FontStyle.Regular);
        _aiChatHistoryBox.AppendText($"{message}\n\n");
        _aiChatHistoryBox.ScrollToCaret();
    }

    private async System.Threading.Tasks.Task SendAiChatQuestionAsync()
    {
        if (_aiChatInputBox == null || _aiChatSendBtn == null || !_aiChatSendBtn.Enabled)
        {
            return;
        }

        string question = _aiChatInputBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(question))
        {
            return;
        }

        _aiChatInputBox.Clear();
        AppendAiChatLine("Bạn", question, ModernUi.Blue);

        _aiChatSendBtn.Enabled = false;
        _aiChatSendBtn.Text = "...";
        try
        {
            var result = await AiAssistantService.AskAssistantAsync(_session, question);
            if (result.Success)
            {
                AppendAiChatLine("Trợ lý AI", result.Reply, Color.FromArgb(109, 40, 217));
            }
            else
            {
                AppendAiChatLine("Hệ thống AI", result.Error, ModernUi.Red);
            }
        }
        finally
        {
            if (_aiChatSendBtn is { IsDisposed: false })
            {
                _aiChatSendBtn.Text = "Gửi ➤";
                _aiChatSendBtn.Enabled = true;
            }
        }
    }

    /// <summary>
    /// Admin-only dialog for configuring EnableAiFeatures, GeminiApiKey, and GeminiModel at runtime.
    /// </summary>
    private void ShowAiConfigDialog()
    {
        if (!IsAdminRole || !RequirePermission(PermissionSystemConfiguration, "cấu hình AI"))
        {
            return;
        }

        var settings = AiAssistantService.GetSettings();
        using var dialog = new Form
        {
            Text = "Cấu hình Gemini AI (Chỉ dành cho Admin)",
            Size = new Size(490, 290),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = ModernUi.Surface,
            Font = ModernUi.Font(9.2f)
        };

        var enableChk = new CheckBox
        {
            Text = "Bật tính năng Gemini AI (EnableAiFeatures)",
            Checked = settings.Enabled,
            ForeColor = ModernUi.Text,
            Font = ModernUi.Font(9.4f, FontStyle.Bold)
        };
        enableChk.SetBounds(20, 18, 430, 26);
        dialog.Controls.Add(enableChk);

        var keyLbl = ModernUi.Label("Gemini API Key", 8.8f, FontStyle.Bold, ModernUi.Text);
        keyLbl.SetBounds(20, 58, 130, 26);
        dialog.Controls.Add(keyLbl);

        var keyInput = ModernUi.TextBox("AIza... / AQ...", 300);
        keyInput.Text = settings.ApiKey;
        keyInput.UseSystemPasswordChar = true;
        keyInput.SetBounds(155, 56, 300, 30);
        dialog.Controls.Add(keyInput);

        var modelLbl = ModernUi.Label("Gemini Model", 8.8f, FontStyle.Bold, ModernUi.Text);
        modelLbl.SetBounds(20, 102, 130, 26);
        dialog.Controls.Add(modelLbl);

        var modelInput = ModernUi.TextBox("gemini-3.5-flash-lite", 300);
        modelInput.Text = string.IsNullOrWhiteSpace(settings.Model) ? "gemini-3.5-flash-lite" : settings.Model;
        modelInput.SetBounds(155, 100, 300, 30);
        dialog.Controls.Add(modelInput);

        var hintLbl = ModernUi.Label("Gợi ý: gemini-3.5-flash-lite (nhanh, hỗ trợ OCR ảnh & tiếng Việt tốt).", 8.2f, FontStyle.Regular, ModernUi.Muted);
        hintLbl.SetBounds(20, 140, 440, 22);
        dialog.Controls.Add(hintLbl);

        var saveBtn = ModernUi.Button("Lưu cấu hình AI", Color.FromArgb(109, 40, 217), 156, 36);
        saveBtn.Location = new Point(299, 186);
        saveBtn.Click += (_, _) =>
        {
            string model = string.IsNullOrWhiteSpace(modelInput.Text) ? "gemini-3.5-flash-lite" : modelInput.Text.Trim();
            UpsertSystemConfig("EnableAiFeatures", enableChk.Checked ? "true" : "false", "Bật/tắt tính năng Gemini AI");
            UpsertSystemConfig("GeminiApiKey", keyInput.Text.Trim(), "Khóa Gemini API");
            UpsertSystemConfig("GeminiModel", model, "Tên model Gemini AI");

            AuditLogDAL.LogAction(_session?.UserID, "Update_AiConfig", "SystemConfig", description: $"AI Enabled={enableChk.Checked}, Model={model}");
            MessageBox.Show(dialog, "Đã lưu cấu hình Gemini AI.", "Cấu hình AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
            dialog.Close();
        };
        dialog.Controls.Add(saveBtn);

        var cancelBtn = ModernUi.OutlineButton("Hủy", 94, 36);
        cancelBtn.Location = new Point(195, 186);
        cancelBtn.Click += (_, _) => dialog.Close();
        dialog.Controls.Add(cancelBtn);

        dialog.ShowDialog(this);
    }
}
