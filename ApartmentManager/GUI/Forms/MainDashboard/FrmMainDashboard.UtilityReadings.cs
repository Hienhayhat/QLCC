using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ApartmentManager.BLL;
using ApartmentManager.DAL;
using ApartmentManager.DTO;
using ApartmentManager.Utilities;

namespace ApartmentManager.GUI.Forms;

public partial class FrmMainDashboard
{
    private void RenderUtilityReadings()
    {
        if (IsResident)
        {
            RenderResidentUtilityReadings();
            return;
        }

        if (!CanManageUtilityReadings())
        {
            MessageBox.Show(this, "Bạn không có quyền truy cập chức năng chỉ số điện nước.", "Phân quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Navigate("dashboard");
            return;
        }

        var page = BeginPage("Chỉ số Điện – Nước", "Quản lý / Chỉ số điện nước");
        int w = PageWorkWidth();
        int y = 72;

        var buildings = BuildingDAL.GetAllBuildings();
        var apartmentsAll = ApartmentDAL.GetAllApartments();
        var floorNumbers = apartmentsAll
            .Select(a => a.FloorNumber)
            .Where(f => f > 0)
            .Distinct()
            .OrderBy(f => f)
            .ToList();

        // Filter & Action bar
        var filterCard = ModernUi.CardPanel(10);
        filterCard.Location = new Point(18, y);
        filterCard.Size = new Size(w, 152);
        page.Controls.Add(filterCard);

        var buildingLabel = ModernUi.Label("Tòa nhà", 8.5f, FontStyle.Bold, ModernUi.Text);
        buildingLabel.SetBounds(14, 10, 150, 18);
        filterCard.Controls.Add(buildingLabel);

        var buildingCombo = ModernUi.ComboBox(Array.Empty<string>(), 170);
        buildingCombo.Font = ModernUi.Font(9.2f);
        buildingCombo.Items.Add(new UiComboItem("Tất cả tòa nhà", 0));
        foreach (var b in buildings)
        {
            buildingCombo.Items.Add(new UiComboItem(b.BuildingName, b.BuildingID));
        }
        buildingCombo.SelectedIndex = 0;
        buildingCombo.SetBounds(14, 30, 170, 30);
        filterCard.Controls.Add(buildingCombo);

        var floorLabel = ModernUi.Label("Tầng", 8.5f, FontStyle.Bold, ModernUi.Text);
        floorLabel.SetBounds(196, 10, 100, 18);
        filterCard.Controls.Add(floorLabel);

        var floorCombo = ModernUi.ComboBox(Array.Empty<string>(), 115);
        floorCombo.Font = ModernUi.Font(9.2f);
        floorCombo.Items.Add(new UiComboItem("Tất cả tầng", 0));
        foreach (int f in floorNumbers)
        {
            floorCombo.Items.Add(new UiComboItem($"Tầng {f}", f));
        }
        floorCombo.SelectedIndex = 0;
        floorCombo.SetBounds(196, 30, 115, 30);
        filterCard.Controls.Add(floorCombo);

        var serviceLabel = ModernUi.Label("Dịch vụ", 8.5f, FontStyle.Bold, ModernUi.Text);
        serviceLabel.SetBounds(323, 10, 120, 18);
        filterCard.Controls.Add(serviceLabel);

        var serviceCombo = ModernUi.ComboBox(Array.Empty<string>(), 140);
        serviceCombo.Font = ModernUi.Font(9.2f);
        serviceCombo.Items.Add(new UiComboItem("⚡ Điện (kWh)", "Electricity"));
        serviceCombo.Items.Add(new UiComboItem("💧 Nước (m³)", "Water"));
        serviceCombo.SelectedIndex = 0;
        serviceCombo.SetBounds(323, 30, 140, 30);
        filterCard.Controls.Add(serviceCombo);

        var monthLabel = ModernUi.Label("Tháng", 8.5f, FontStyle.Bold, ModernUi.Text);
        monthLabel.SetBounds(475, 10, 70, 18);
        filterCard.Controls.Add(monthLabel);

        var monthNum = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 12,
            Value = DateTime.Now.Month,
            Font = ModernUi.Font(9.2f),
            BackColor = ThemeManager.InputBack,
            ForeColor = ModernUi.Text
        };
        monthNum.SetBounds(475, 30, 76, 30);
        filterCard.Controls.Add(monthNum);

        var yearLabel = ModernUi.Label("Năm", 8.5f, FontStyle.Bold, ModernUi.Text);
        yearLabel.SetBounds(563, 10, 80, 18);
        filterCard.Controls.Add(yearLabel);

        var yearNum = new NumericUpDown
        {
            Minimum = 2020,
            Maximum = DateTime.Now.Year + 2,
            Value = DateTime.Now.Year,
            Font = ModernUi.Font(9.2f),
            BackColor = ThemeManager.InputBack,
            ForeColor = ModernUi.Text
        };
        yearNum.SetBounds(563, 30, 86, 30);
        filterCard.Controls.Add(yearNum);

        var rateLabel = ModernUi.Label("Đơn giá mặc định (VNĐ)", 8.5f, FontStyle.Bold, ModernUi.Text);
        rateLabel.SetBounds(664, 10, 160, 18);
        filterCard.Controls.Add(rateLabel);

        var rateInput = ModernUi.TextBox("3500", 110);
        rateInput.SetBounds(664, 30, 110, 30);
        filterCard.Controls.Add(rateInput);

        var applyRateButton = ModernUi.OutlineButton("Áp đơn giá", 114, 30);
        applyRateButton.Location = new Point(782, 30);
        filterCard.Controls.Add(applyRateButton);

        // Row 2 action buttons in a clean auto-wrapping FlowLayoutPanel so text NEVER clips
        var actionFlow = new FlowLayoutPanel
        {
            Location = new Point(12, 70),
            Size = new Size(w - 24, 42),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent
        };
        filterCard.Controls.Add(actionFlow);

        var loadButton = ModernUi.Button("⟳ Tải danh sách", ModernUi.Blue, 146, 34);
        loadButton.Margin = new Padding(2, 2, 8, 2);
        actionFlow.Controls.Add(loadButton);

        var saveButton = ModernUi.Button("✓ Lưu chỉ số", ModernUi.Green, 134, 34);
        saveButton.Margin = new Padding(0, 2, 8, 2);
        actionFlow.Controls.Add(saveButton);

        var downloadTemplateBtn = ModernUi.OutlineButton("⬇ Tải mẫu Excel", 150, 34);
        downloadTemplateBtn.Margin = new Padding(0, 2, 8, 2);
        actionFlow.Controls.Add(downloadTemplateBtn);

        var importExcelBtn = ModernUi.Button("⬆ Nhập Excel", ModernUi.Teal, 140, 34);
        importExcelBtn.Margin = new Padding(0, 2, 8, 2);
        actionFlow.Controls.Add(importExcelBtn);

        var generateBillBtn = ModernUi.Button("⚡ Tạo hóa đơn tháng", ModernUi.Orange, 182, 34);
        generateBillBtn.Margin = new Padding(0, 2, 8, 2);
        actionFlow.Controls.Add(generateBillBtn);

        var aiAnomalyBtn = ModernUi.Button("🤖 AI Kiểm tra bất thường", ModernUi.Purple, 206, 34);
        aiAnomalyBtn.Margin = new Padding(0, 2, 8, 2);
        actionFlow.Controls.Add(aiAnomalyBtn);

        var summaryLabel = ModernUi.Label("", 8.8f, FontStyle.Bold, ModernUi.Blue);
        summaryLabel.SetBounds(14, 118, w - 28, 24);
        summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
        summaryLabel.AutoEllipsis = true;
        filterCard.Controls.Add(summaryLabel);

        y += 166;

        // Editable DataGrid Section
        var gridSection = ModernUi.Section("Bảng ghi nhận chỉ số (nhập trực tiếp vào cột Chỉ số mới)", w, 520);
        gridSection.Location = new Point(18, y);
        page.Controls.Add(gridSection);

        var grid = ModernUi.Grid();
        grid.ReadOnly = false;
        grid.Location = new Point(14, 46);
        grid.Size = new Size(w - 28, 456);
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        gridSection.Controls.Add(grid);

        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ApartmentCode", HeaderText = "Mã căn hộ", ReadOnly = true, FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BuildingFloor", HeaderText = "Tòa / Tầng", ReadOnly = true, FillWeight = 95 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ResidentName", HeaderText = "Chủ hộ / Cư dân", ReadOnly = true, FillWeight = 140 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OldIndex", HeaderText = "Chỉ số cũ", ReadOnly = true, FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "NewIndex", HeaderText = "Chỉ số mới ✎", ReadOnly = false, FillWeight = 95 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Consumption", HeaderText = "Tiêu thụ", ReadOnly = true, FillWeight = 80 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "UnitPrice", HeaderText = "Đơn giá", ReadOnly = false, FillWeight = 90 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalAmount", HeaderText = "Thành tiền (VNĐ)", ReadOnly = true, FillWeight = 110 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Trạng thái", ReadOnly = true, FillWeight = 95 });
        grid.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "AiScanMeter",
            HeaderText = "AI Scan",
            Text = "📷 Quét AI",
            UseColumnTextForButtonValue = true,
            FlatStyle = FlatStyle.Flat,
            FillWeight = 82
        });

        foreach (DataGridViewColumn col in grid.Columns)
        {
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
        }
        grid.Columns["NewIndex"]!.DefaultCellStyle.BackColor = Color.FromArgb(255, 252, 232);
        grid.Columns["NewIndex"]!.DefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
        grid.Columns["NewIndex"]!.DefaultCellStyle.Font = ModernUi.Font(9f, FontStyle.Bold);

        List<UtilityReadingDTO> currentRows = new();
        bool bindingGrid = false;

        string SelectedService() => (serviceCombo.SelectedItem as UiComboItem)?.Value?.ToString() ?? "Electricity";
        int SelectedBuildingId() => Convert.ToInt32((buildingCombo.SelectedItem as UiComboItem)?.Value ?? 0);
        int SelectedFloorNumber() => Convert.ToInt32((floorCombo.SelectedItem as UiComboItem)?.Value ?? 0);

        void UpdateSummary()
        {
            decimal totalConsumption = currentRows.Sum(r => r.Consumption);
            decimal totalAmount = currentRows.Sum(r => r.TotalAmount);
            int billed = currentRows.Count(r => r.IsBilled);
            string unit = SelectedService() == "Water" ? "m³" : "kWh";
            summaryLabel.Text = $"{currentRows.Count} căn • {totalConsumption:N1} {unit} • {totalAmount:N0} VNĐ ({billed} đã xuất HĐ)";
        }

        void LoadGrid()
        {
            bindingGrid = true;
            try
            {
                string service = SelectedService();
                int month = (int)monthNum.Value;
                int year = (int)yearNum.Value;
                int bId = SelectedBuildingId();
                int floor = SelectedFloorNumber();

                decimal defaultRate = UtilityReadingBLL.GetDefaultUnitPrice(service);
                rateInput.Text = defaultRate.ToString("0", CultureInfo.InvariantCulture);

                currentRows = UtilityReadingBLL.GetReadingsForPeriod(
                    month, year, service,
                    bId > 0 ? bId : null,
                    floor > 0 ? floor : null);

                grid.Rows.Clear();
                foreach (var item in currentRows)
                {
                    string statusText = item.IsBilled
                        ? "Đã xuất hóa đơn"
                        : item.HasReading ? "Đã ghi (chưa xuất)" : "Chưa ghi";

                    int rowIdx = grid.Rows.Add(
                        item.ApartmentCode,
                        $"{item.BuildingName} - T{item.FloorNumber}",
                        string.IsNullOrWhiteSpace(item.ResidentName) ? "-" : item.ResidentName,
                        item.OldIndex.ToString("N2"),
                        item.NewIndex.ToString("N2"),
                        item.Consumption.ToString("N2"),
                        item.UnitPrice.ToString("N0"),
                        item.TotalAmount.ToString("N0"),
                        statusText);

                    var row = grid.Rows[rowIdx];
                    row.Tag = item;
                    if (item.IsBilled)
                    {
                        row.Cells["NewIndex"].ReadOnly = true;
                        row.Cells["UnitPrice"].ReadOnly = true;
                        row.Cells["Status"].Style.ForeColor = ModernUi.Green;
                    }
                    else if (item.HasReading)
                    {
                        row.Cells["Status"].Style.ForeColor = ModernUi.Blue;
                    }
                    else
                    {
                        row.Cells["Status"].Style.ForeColor = ModernUi.Orange;
                    }
                }

                UpdateSummary();
            }
            finally
            {
                bindingGrid = false;
            }
        }

        grid.CellEndEdit += (_, e) =>
        {
            if (bindingGrid || e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count)
            {
                return;
            }

            var row = grid.Rows[e.RowIndex];
            if (row.Tag is not UtilityReadingDTO item || item.IsBilled)
            {
                return;
            }

            if (grid.Columns[e.ColumnIndex].Name == "NewIndex")
            {
                string raw = Convert.ToString(row.Cells["NewIndex"].Value)?.Trim() ?? "";
                if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal newIdx) &&
                    !decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out newIdx))
                {
                    MessageBox.Show(this, "Chỉ số mới phải là số hợp lệ.", "Kiểm tra dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    row.Cells["NewIndex"].Value = item.NewIndex.ToString("N2");
                    return;
                }

                if (newIdx < item.OldIndex)
                {
                    MessageBox.Show(this, $"Chỉ số mới ({newIdx:N2}) không được nhỏ hơn chỉ số cũ ({item.OldIndex:N2}).", "Kiểm tra dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    row.Cells["NewIndex"].Value = item.NewIndex.ToString("N2");
                    return;
                }

                item.NewIndex = newIdx;
            }
            else if (grid.Columns[e.ColumnIndex].Name == "UnitPrice")
            {
                string raw = Convert.ToString(row.Cells["UnitPrice"].Value)?.Trim() ?? "";
                if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal rate) &&
                    !decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out rate) || rate < 0)
                {
                    MessageBox.Show(this, "Đơn giá phải là số không âm.", "Kiểm tra dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    row.Cells["UnitPrice"].Value = item.UnitPrice.ToString("N0");
                    return;
                }

                item.UnitPrice = rate;
            }

            item.Consumption = Math.Round(item.NewIndex - item.OldIndex, 2, MidpointRounding.AwayFromZero);
            item.TotalAmount = Math.Round(item.Consumption * item.UnitPrice, 0, MidpointRounding.AwayFromZero);

            row.Cells["NewIndex"].Value = item.NewIndex.ToString("N2");
            row.Cells["Consumption"].Value = item.Consumption.ToString("N2");
            row.Cells["UnitPrice"].Value = item.UnitPrice.ToString("N0");
            row.Cells["TotalAmount"].Value = item.TotalAmount.ToString("N0");
            UpdateSummary();
        };

        applyRateButton.Click += (_, _) =>
        {
            if (!decimal.TryParse(rateInput.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal newRate) || newRate < 0)
            {
                MessageBox.Show(this, "Đơn giá không hợp lệ.", "Đơn giá", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            UtilityReadingBLL.UpdateDefaultUnitPrice(SelectedService(), newRate, _session?.UserID);
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.Tag is UtilityReadingDTO item && !item.IsBilled)
                {
                    item.UnitPrice = newRate;
                    item.TotalAmount = Math.Round(item.Consumption * item.UnitPrice, 0, MidpointRounding.AwayFromZero);
                    row.Cells["UnitPrice"].Value = item.UnitPrice.ToString("N0");
                    row.Cells["TotalAmount"].Value = item.TotalAmount.ToString("N0");
                }
            }
            UpdateSummary();
            MessageBox.Show(this, $"Đã áp đơn giá {newRate:N0} VNĐ cho các dòng chưa xuất hóa đơn.", "Đơn giá", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        loadButton.Click += (_, _) => LoadGrid();
        buildingCombo.SelectedIndexChanged += (_, _) => LoadGrid();
        floorCombo.SelectedIndexChanged += (_, _) => LoadGrid();
        serviceCombo.SelectedIndexChanged += (_, _) => LoadGrid();
        monthNum.ValueChanged += (_, _) => LoadGrid();
        yearNum.ValueChanged += (_, _) => LoadGrid();

        saveButton.Click += (_, _) =>
        {
            grid.EndEdit();
            var toSave = currentRows.Where(r => !r.IsBilled && (r.NewIndex > r.OldIndex || r.HasReading)).ToList();
            if (toSave.Count == 0)
            {
                MessageBox.Show(this, "Chưa có dòng nào thay đổi chỉ số mới để lưu.", "Lưu chỉ số", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var result = UtilityReadingBLL.SaveReadingsBatch(toSave, _session?.UserID);
            MessageBox.Show(this, result.Message, "Lưu chỉ số", MessageBoxButtons.OK,
                result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (result.Success)
            {
                LoadGrid();
            }
        };

        downloadTemplateBtn.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Lưu file mẫu chỉ số điện nước",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"MauChiSo_{SelectedService()}_T{(int)monthNum.Value:00}_{(int)yearNum.Value}.xlsx"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            int bId = SelectedBuildingId();
            int floor = SelectedFloorNumber();
            var res = UtilityReadingBLL.ExportExcelTemplate(
                sfd.FileName, (int)monthNum.Value, (int)yearNum.Value, SelectedService(),
                bId > 0 ? bId : null, floor > 0 ? floor : null);

            MessageBox.Show(this, res.Message, "Tải mẫu Excel", MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        };

        importExcelBtn.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Chọn file Excel chỉ số điện nước",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                CheckFileExists = true
            };
            if (ofd.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            var parsed = UtilityReadingBLL.ParseAndValidateExcelImport(
                ofd.FileName, (int)monthNum.Value, (int)yearNum.Value, SelectedService());

            if (!parsed.Success)
            {
                MessageBox.Show(this, parsed.Message, "Nhập Excel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (ShowUtilityImportPreviewDialog(parsed.Preview))
            {
                LoadGrid();
            }
        };

        grid.CellContentClick += async (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
            if (grid.Columns[e.ColumnIndex].Name != "AiScanMeter") return;

            var row = grid.Rows[e.RowIndex];
            if (row.Tag is not UtilityReadingDTO item) return;
            if (item.IsBilled)
            {
                MessageBox.Show(this, $"Căn hộ {item.ApartmentCode} đã xuất hóa đơn kỳ này nên không thể ghi đè chỉ số.", "AI Scan Meter", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var (ready, readyMsg) = AiAssistantService.CheckAvailability();
            if (!ready)
            {
                MessageBox.Show(this, readyMsg, "AI Scan Meter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var ofd = new OpenFileDialog
            {
                Title = $"Chọn ảnh công tơ / đồng hồ — Căn {item.ApartmentCode}",
                Filter = "Ảnh đồng hồ (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp",
                CheckFileExists = true
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            string ext = System.IO.Path.GetExtension(ofd.FileName).ToLowerInvariant();
            string mime = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };

            string prevSummary = summaryLabel.Text;
            summaryLabel.Text = $"🤖 Đang quét ảnh đồng hồ căn {item.ApartmentCode}...";
            grid.Enabled = false;
            try
            {
                byte[] imgBytes = await System.IO.File.ReadAllBytesAsync(ofd.FileName);
                var ocr = await AiAssistantService.ParseMeterReadingFromImageAsync(imgBytes, mime, SelectedService(), item.OldIndex);

                if (!ocr.Success || !ocr.Reading.HasValue)
                {
                    MessageBox.Show(this, ocr.ErrorMessage, "AI Scan Meter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    summaryLabel.Text = prevSummary;
                    return;
                }

                if (ocr.Reading.Value < item.OldIndex)
                {
                    MessageBox.Show(this,
                        $"AI đọc được chỉ số {ocr.Reading.Value:N2} (độ tin cậy: {ocr.Confidence}), nhưng nhỏ hơn chỉ số cũ ({item.OldIndex:N2}).\nGhi chú AI: {ocr.Notes}\nVui lòng kiểm tra lại ảnh hoặc nhập tay.",
                        "AI Scan Meter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    summaryLabel.Text = prevSummary;
                    return;
                }

                item.NewIndex = ocr.Reading.Value;
                item.Consumption = Math.Round(item.NewIndex - item.OldIndex, 2, MidpointRounding.AwayFromZero);
                item.TotalAmount = Math.Round(item.Consumption * item.UnitPrice, 0, MidpointRounding.AwayFromZero);

                row.Cells["NewIndex"].Value = item.NewIndex.ToString("N2");
                row.Cells["Consumption"].Value = item.Consumption.ToString("N2");
                row.Cells["TotalAmount"].Value = item.TotalAmount.ToString("N0");
                UpdateSummary();

                MessageBox.Show(this,
                    $"AI quét thành công căn {item.ApartmentCode}!\n• Chỉ số mới: {item.NewIndex:N2}\n• Tiêu thụ: {item.Consumption:N2}\n• Thành tiền: {item.TotalAmount:N0} VNĐ\n• Độ tin cậy: {ocr.Confidence}\n• Ghi chú: {ocr.Notes}\n\nNhấn 'Lưu chỉ số' để lưu vào CSDL.",
                    "AI Scan Meter", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Lỗi đọc ảnh đồng hồ: {ex.Message}", "AI Scan Meter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                summaryLabel.Text = prevSummary;
            }
            finally
            {
                if (!grid.IsDisposed) grid.Enabled = true;
            }
        };

        aiAnomalyBtn.Click += async (_, _) =>
        {
            grid.EndEdit();
            int month = (int)monthNum.Value;
            int year = (int)yearNum.Value;
            string svc = SelectedService();

            aiAnomalyBtn.Enabled = false;
            string prevText = aiAnomalyBtn.Text;
            aiAnomalyBtn.Text = "🤖 Đang phân tích...";
            try
            {
                var priorAvg = UtilityReadingDAL.GetPreviousAverageConsumption(month, year, svc);
                var result = await AiAssistantService.AnalyzeUtilityAnomaliesAsync(month, year, svc, currentRows, priorAvg);

                // Highlight spiked rows in grid regardless of AI availability
                var spikedIds = result.Anomalies.Select(a => a.ApartmentId).ToHashSet();
                foreach (DataGridViewRow r in grid.Rows)
                {
                    if (r.Tag is UtilityReadingDTO dto && spikedIds.Contains(dto.ApartmentId))
                    {
                        r.Cells["Consumption"].Style.BackColor = Color.FromArgb(254, 226, 226);
                        r.Cells["Consumption"].Style.ForeColor = ModernUi.Red;
                        r.Cells["Consumption"].Style.Font = ModernUi.Font(8.8f, FontStyle.Bold);
                    }
                }

                if (!result.Success)
                {
                    string localNote = result.Anomalies.Count > 0
                        ? $"\n\n(Phát hiện cục bộ {result.Anomalies.Count} căn tăng >35% và đã tô đỏ trên bảng.)"
                        : "\n\n(Kiểm tra cục bộ: chưa phát hiện căn nào tăng >35% so với các tháng trước.)";
                    MessageBox.Show(this, result.Error + localNote, "AI Kiểm tra bất thường", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                ShowUtilityAnomaliesDialog(svc, month, year, result.Anomalies, result.AiSummary);
            }
            finally
            {
                if (!aiAnomalyBtn.IsDisposed)
                {
                    aiAnomalyBtn.Text = prevText;
                    aiAnomalyBtn.Enabled = true;
                }
            }
        };

        generateBillBtn.Click += (_, _) =>
        {
            ShowBatchMonthlyInvoiceDialog();
            LoadGrid();
        };

        LoadGrid();
    }

    private bool ShowUtilityImportPreviewDialog(UtilityExcelImportPreview preview)
    {
        using var dialog = new Form
        {
            Text = $"Xem trước nhập Excel ({preview.ServiceType} - T{preview.Month:00}/{preview.Year})",
            Size = new Size(860, 560),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = ModernUi.Surface,
            Font = ModernUi.Font(9.2f)
        };

        var summary = ModernUi.Label(
            $"Hợp lệ: {preview.ValidRows.Count} dòng  •  Lỗi: {preview.InvalidRows.Count} dòng  •  Tổng tiền hợp lệ: {preview.ValidRows.Sum(r => r.TotalAmount):N0} VNĐ",
            10f, FontStyle.Bold, preview.InvalidRows.Count > 0 ? ModernUi.Orange : ModernUi.Green);
        summary.SetBounds(16, 12, 810, 26);
        dialog.Controls.Add(summary);

        var grid = ModernUi.Grid();
        grid.SetBounds(16, 46, 810, 410);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dòng", FillWeight = 50 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Căn hộ", FillWeight = 80 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cư dân", FillWeight = 130 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chỉ số cũ", FillWeight = 75 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chỉ số mới", FillWeight = 75 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tiêu thụ", FillWeight = 70 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thành tiền", FillWeight = 95 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kết quả kiểm tra", FillWeight = 185 });

        foreach (var inv in preview.InvalidRows)
        {
            int idx = grid.Rows.Add(inv.RowNumber, inv.ApartmentCode, inv.ResidentName, inv.OldIndex.ToString("N2"), inv.NewIndex.ToString("N2"), "-", "-", $"❌ {inv.ErrorMessage}");
            grid.Rows[idx].DefaultCellStyle.ForeColor = ModernUi.Red;
        }
        foreach (var val in preview.ValidRows)
        {
            int idx = grid.Rows.Add(val.RowNumber, val.ApartmentCode, val.ResidentName, val.OldIndex.ToString("N2"), val.NewIndex.ToString("N2"), val.Consumption.ToString("N2"), val.TotalAmount.ToString("N0"), "✓ Hợp lệ");
            grid.Rows[idx].DefaultCellStyle.ForeColor = ModernUi.Green;
        }
        dialog.Controls.Add(grid);

        bool saved = false;
        var btnSave = ModernUi.Button($"Lưu {preview.ValidRows.Count} dòng hợp lệ", ModernUi.Green, 190, 36);
        btnSave.Location = new Point(526, 470);
        btnSave.Enabled = preview.ValidRows.Count > 0;
        btnSave.Click += (_, _) =>
        {
            var dtos = preview.ValidRows.Select(r => new UtilityReadingDTO
            {
                ApartmentId = r.ApartmentId,
                ApartmentCode = r.ApartmentCode,
                ServiceType = preview.ServiceType,
                Month = preview.Month,
                Year = preview.Year,
                OldIndex = r.OldIndex,
                NewIndex = r.NewIndex,
                Consumption = r.Consumption,
                UnitPrice = r.UnitPrice,
                TotalAmount = r.TotalAmount
            }).ToList();

            var res = UtilityReadingBLL.SaveReadingsBatch(dtos, _session?.UserID);
            MessageBox.Show(dialog, res.Message, "Nhập Excel", MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (res.Success)
            {
                saved = true;
                dialog.Close();
            }
        };
        dialog.Controls.Add(btnSave);

        var btnClose = ModernUi.OutlineButton("Đóng", 100, 36);
        btnClose.Location = new Point(726, 470);
        btnClose.Click += (_, _) => dialog.Close();
        dialog.Controls.Add(btnClose);

        dialog.ShowDialog(this);
        return saved;
    }

    private void RenderResidentUtilityReadings()
    {
        var page = BeginPage("Chỉ số Điện – Nước căn hộ", "Thông tin / Chỉ số điện nước");
        int w = PageWorkWidth();
        int y = 72;

        var readings = _session?.UserID > 0
            ? UtilityReadingBLL.GetReadingsForResident(_session.UserID)
            : new List<UtilityReadingDTO>();

        var infoCard = ModernUi.CardPanel(10);
        infoCard.Location = new Point(18, y);
        infoCard.Size = new Size(w, 68);
        var infoLabel = ModernUi.Label(
            readings.Count > 0
                ? $"Lịch sử chỉ số Điện – Nước của căn hộ {readings[0].ApartmentCode} ({readings.Count} bản ghi — chỉ xem)."
                : "Chưa có bản ghi chỉ số Điện – Nước nào cho căn hộ của bạn.",
            9.6f, FontStyle.Bold, ModernUi.Heading);
        infoLabel.SetBounds(16, 18, w - 32, 30);
        infoCard.Controls.Add(infoLabel);
        page.Controls.Add(infoCard);

        y += 82;

        var section = ModernUi.Section("Lịch sử tiêu thụ Điện – Nước", w, 520);
        section.Location = new Point(18, y);
        page.Controls.Add(section);

        var grid = ModernUi.Grid();
        grid.Location = new Point(14, 46);
        grid.Size = new Size(w - 28, 456);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kỳ", FillWeight = 75 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Căn hộ", FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dịch vụ", FillWeight = 95 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chỉ số cũ", FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chỉ số mới", FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tiêu thụ", FillWeight = 80 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Đơn giá", FillWeight = 85 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thành tiền", FillWeight = 105 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Trạng thái", FillWeight = 105 });

        foreach (var r in readings)
        {
            string svc = string.Equals(r.ServiceType, "Water", StringComparison.OrdinalIgnoreCase) ? "💧 Nước" : "⚡ Điện";
            string unit = string.Equals(r.ServiceType, "Water", StringComparison.OrdinalIgnoreCase) ? "m³" : "kWh";
            grid.Rows.Add(
                $"T{r.Month:00}/{r.Year}",
                r.ApartmentCode,
                svc,
                r.OldIndex.ToString("N2"),
                r.NewIndex.ToString("N2"),
                $"{r.Consumption:N2} {unit}",
                $"{r.UnitPrice:N0} đ",
                $"{r.TotalAmount:N0} VNĐ",
                r.IsBilled ? "Đã tính hóa đơn" : "Chờ xuất hóa đơn");
        }

        section.Controls.Add(grid);
    }

    private void ShowUtilityAnomaliesDialog(string serviceType, int month, int year, List<UtilityAnomalyItem> anomalies, string aiSummary)
    {
        string svcLabel = string.Equals(serviceType, "Water", StringComparison.OrdinalIgnoreCase) ? "Nước (m³)" : "Điện (kWh)";
        using var dialog = new Form
        {
            Text = $"AI Phân tích bất thường {svcLabel} — T{month:00}/{year}",
            Size = new Size(760, 560),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = ModernUi.Surface,
            Font = ModernUi.Font(9.2f)
        };

        var headerLbl = ModernUi.Label(
            anomalies.Count > 0
                ? $"⚠ Phát hiện {anomalies.Count} căn hộ tiêu thụ tăng bất thường (>35% so với trung bình các tháng trước)"
                : "✓ Không phát hiện căn hộ nào tiêu thụ tăng đột biến (>35%)",
            10f, FontStyle.Bold, anomalies.Count > 0 ? ModernUi.Red : ModernUi.Green);
        headerLbl.SetBounds(16, 12, 710, 26);
        dialog.Controls.Add(headerLbl);

        var grid = ModernUi.Grid();
        grid.SetBounds(16, 44, 710, 220);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Căn hộ", FillWeight = 90 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cư dân", FillWeight = 150 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "TB các tháng trước", FillWeight = 110 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tiêu thụ kỳ này", FillWeight = 110 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mức tăng", FillWeight = 90 });

        foreach (var a in anomalies)
        {
            int idx = grid.Rows.Add(
                a.ApartmentCode,
                string.IsNullOrWhiteSpace(a.ResidentName) ? "-" : a.ResidentName,
                a.PreviousAvgConsumption.ToString("N1"),
                a.CurrentConsumption.ToString("N1"),
                $"+{a.PercentIncrease:N1}%");
            grid.Rows[idx].Cells[4].Style.ForeColor = ModernUi.Red;
            grid.Rows[idx].Cells[4].Style.Font = ModernUi.Font(8.8f, FontStyle.Bold);
        }
        dialog.Controls.Add(grid);

        var aiTitle = ModernUi.Label("🤖 Nhận định & khuyến nghị từ Gemini AI", 9.4f, FontStyle.Bold, ModernUi.Purple);
        aiTitle.SetBounds(16, 274, 400, 22);
        dialog.Controls.Add(aiTitle);

        var aiBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Location = new Point(16, 300),
            Size = new Size(710, 165),
            Font = ModernUi.Font(9.2f),
            BackColor = Utilities.ThemeManager.InputBack,
            ForeColor = ModernUi.Text,
            Text = string.IsNullOrWhiteSpace(aiSummary) ? "Không có nhận định bổ sung." : aiSummary
        };
        dialog.Controls.Add(aiBox);

        var closeBtn = ModernUi.Button("Đóng", ModernUi.Blue, 104, 34);
        closeBtn.Location = new Point(622, 476);
        closeBtn.Click += (_, _) => dialog.Close();
        dialog.Controls.Add(closeBtn);

        dialog.ShowDialog(this);
    }
}
