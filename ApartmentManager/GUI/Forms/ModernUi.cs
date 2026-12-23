using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

using ApartmentManager.Utilities;

namespace ApartmentManager.GUI.Forms;

internal static class ModernUi
{
    public static Color Navy => ThemeManager.Navy;
    public static Color Navy2 => ThemeManager.Navy2;
    public static Color Heading => ThemeManager.IsDarkMode ? Color.FromArgb(244, 244, 245) : Color.FromArgb(0, 48, 104);
    public static Color AccentTitle => ThemeManager.IsDarkMode ? Color.FromArgb(96, 165, 250) : Blue;
    public static Color SidebarTop => ThemeManager.SidebarTop;
    public static Color SidebarBottom => ThemeManager.SidebarBottom;
    public static readonly Color Blue = Color.FromArgb(21, 96, 205);
    public static Color LightBlue => ThemeManager.LightBlue;
    public static Color Surface => ThemeManager.Surface;
    public static Color Card => ThemeManager.Card;
    public static Color Border => ThemeManager.Border;
    public static Color Header => ThemeManager.HeaderSurface;
    public static Color Text => ThemeManager.Text;
    public static Color Muted => ThemeManager.Muted;
    public static readonly Color Green = Color.FromArgb(37, 150, 60);
    public static readonly Color Orange = Color.FromArgb(245, 137, 18);
    public static readonly Color Red = Color.FromArgb(220, 48, 53);
    public static readonly Color Purple = Color.FromArgb(125, 54, 190);
    public static readonly Color Teal = Color.FromArgb(6, 137, 159);

    public static Font Font(float size, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style);

    public static Label Label(string text, float size = 9.5f, FontStyle style = FontStyle.Regular, Color? color = null)
    {
        return new Label
        {
            Text = text,
            Font = Font(size, style),
            ForeColor = color ?? Text,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    public static RoundedPanel CardPanel(int radius = 10)
    {
        return new RoundedPanel
        {
            Radius = radius,
            BackColor = Card,
            BorderColor = Border,
            Padding = new Padding(12)
        };
    }

    public static RoundedPanel SearchBox(string placeholder = "Tìm kiếm nhanh...", int width = 310, int height = 36)
    {
        var wrapper = CardPanel(8);
        wrapper.Size = new Size(width, height);
        wrapper.BackColor = ThemeManager.InputBack;
        wrapper.BorderColor = Border;
        wrapper.Padding = new Padding(0);

        var input = new TextBox
        {
            PlaceholderText = placeholder,
            BorderStyle = BorderStyle.None,
            Font = Font(9.5f),
            ForeColor = Text,
            BackColor = ThemeManager.InputBack,
            Location = new Point(14, 9),
            Width = width - 54,
            Height = height - 12
        };
        wrapper.Controls.Add(input);

        var icon = Label("⌕", 18f, FontStyle.Regular, Muted);
        icon.Location = new Point(width - 39, 3);
        icon.Size = new Size(30, height - 6);
        icon.TextAlign = ContentAlignment.MiddleCenter;
        wrapper.Controls.Add(icon);

        void LayoutSearch()
        {
            input.Location = new Point(14, Math.Max(8, (wrapper.Height - input.Height) / 2));
            input.Width = Math.Max(110, wrapper.Width - 54);
            icon.Location = new Point(wrapper.Width - 39, 3);
            icon.Height = wrapper.Height - 6;
        }

        wrapper.Resize += (_, _) => LayoutSearch();
        LayoutSearch();

        return wrapper;
    }

    public static Button IconButton(string text, int size = 34)
    {
        var button = new Button
        {
            Text = text,
            Size = new Size(size, size),
            BackColor = Card,
            ForeColor = Muted,
            FlatStyle = FlatStyle.Flat,
            Font = Font(15f, FontStyle.Regular),
            Cursor = Cursors.Hand,
            TabStop = false,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = LightBlue;
        button.FlatAppearance.MouseDownBackColor = ThemeManager.GridSelect;
        return button;
    }

    public static Button Button(string text, Color backColor, int width = 128, int height = 38)
    {
        var button = new Button
        {
            Text = text,
            Size = new Size(width, height),
            BackColor = backColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = Font(8.8f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(2, 0, 2, 1),
            AutoEllipsis = false,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(backColor, 0.12f);
        button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(backColor, 0.06f);
        ApplyRoundedRegion(button, 8);
        button.SizeChanged += (_, _) =>
        {
            if (button.FlatAppearance.BorderSize == 0)
            {
                ApplyRoundedRegion(button, 8);
            }
        };
        return button;
    }

    internal static void ApplyRoundedRegion(Control control, int radius)
    {
        if (control.Width <= 2 || control.Height <= 2)
        {
            return;
        }

        int d = Math.Min(radius * 2, Math.Min(control.Width, control.Height));
        using var path = new GraphicsPath();
        path.AddArc(0, 0, d, d, 180, 90);
        path.AddArc(control.Width - d, 0, d, d, 270, 90);
        path.AddArc(control.Width - d, control.Height - d, d, d, 0, 90);
        path.AddArc(0, control.Height - d, d, d, 90, 90);
        path.CloseFigure();

        var oldRegion = control.Region;
        control.Region = new Region(path);
        oldRegion?.Dispose();
    }

    public static Button OutlineButton(string text, int width = 120, int height = 34)
    {
        var button = Button(text, Card, width, height);
        button.Region?.Dispose();
        button.Region = null;
        button.ForeColor = ThemeManager.IsDarkMode ? Color.FromArgb(147, 197, 253) : Blue;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = LightBlue;
        return button;
    }

    public static TextBox TextBox(string placeholder = "", int width = 220)
    {
        return new TextBox
        {
            Width = width,
            Height = 32,
            Font = Font(9.5f),
            PlaceholderText = placeholder,
            BackColor = ThemeManager.InputBack,
            ForeColor = Text,
            BorderStyle = BorderStyle.FixedSingle
        };
    }

    public static ComboBox ComboBox(IEnumerable<string> items, int width = 170)
    {
        var combo = new ComboBox
        {
            Width = width,
            Height = 32,
            Font = Font(9.5f),
            BackColor = ThemeManager.InputBack,
            ForeColor = Text,
            FlatStyle = ThemeManager.IsDarkMode ? FlatStyle.Flat : FlatStyle.Standard,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        combo.Items.AddRange(items.Cast<object>().ToArray());
        if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }
        return combo;
    }

    public static DataGridView Grid()
    {
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Card,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            EnableHeadersVisualStyles = false,
            GridColor = Border,
            MultiSelect = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            RowTemplate = { Height = 34 },
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };

        grid.ColumnHeadersDefaultCellStyle.BackColor = Header;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
        grid.ColumnHeadersDefaultCellStyle.Font = Font(8.8f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.DefaultCellStyle.BackColor = Card;
        grid.DefaultCellStyle.Font = Font(8.8f);
        grid.DefaultCellStyle.ForeColor = Text;
        grid.DefaultCellStyle.SelectionBackColor = ThemeManager.GridSelect;
        grid.DefaultCellStyle.SelectionForeColor = Text;
        grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
        grid.AlternatingRowsDefaultCellStyle.BackColor = ThemeManager.GridAltRow;
        typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(grid, true);
        return grid;
    }

    public static void AddColumn(DataGridView grid, string header, string property, float fill = 1f, DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleCenter)
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = header,
            DataPropertyName = property,
            FillWeight = fill,
            DefaultCellStyle = { Alignment = align }
        });
    }

    public static RoundedPanel Section(string title, int width, int height)
    {
        var panel = CardPanel();
        panel.Size = new Size(width, height);
        panel.Radius = 12;
        panel.BorderColor = Border;
        panel.Padding = Padding.Empty;

        var label = Label(title.ToUpperInvariant(), 9.5f, FontStyle.Bold, AccentTitle);
        label.Location = new Point(12, 8);
        label.Size = new Size(width - 24, 24);
        label.AutoEllipsis = true;
        panel.Controls.Add(label);

        void LayoutSectionHeader()
        {
            label.SetBounds(16, 10, Math.Max(80, panel.Width - 32), 24);
        }

        panel.Resize += (_, _) => LayoutSectionHeader();
        LayoutSectionHeader();
        return panel;
    }

    public static Label Badge(string text, Color color)
    {
        Color darkBack = Color.FromArgb(
            Math.Min(255, (color.R / 5) + 34),
            Math.Min(255, (color.G / 5) + 36),
            Math.Min(255, (color.B / 5) + 42));
        Color darkFore = Color.FromArgb(
            Math.Min(255, color.R + (255 - color.R) * 45 / 100),
            Math.Min(255, color.G + (255 - color.G) * 45 / 100),
            Math.Min(255, color.B + (255 - color.B) * 45 / 100));

        return new Label
        {
            Text = text,
            AutoSize = false,
            Height = 22,
            Padding = new Padding(8, 2, 8, 2),
            Font = Font(8.4f, FontStyle.Bold),
            ForeColor = ThemeManager.IsDarkMode ? darkFore : color,
            BackColor = ThemeManager.IsDarkMode ? darkBack : Color.FromArgb(245, 250, 255),
            TextAlign = ContentAlignment.MiddleCenter
        };
    }

    public static RoundedPanel StatCard(string title, string value, string unit, Color accent, string iconText, string trend, int width, int height = 126)
    {
        var card = CardPanel();
        card.Size = new Size(width, height);

        var titleLabel = Label(title.ToUpperInvariant(), 8.4f, FontStyle.Bold, accent);
        titleLabel.AutoEllipsis = true;
        titleLabel.TextAlign = ContentAlignment.MiddleCenter;
        card.Controls.Add(titleLabel);

        var icon = new CircleLabel
        {
            Text = iconText,
            CircleColor = accent,
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleCenter
        };
        card.Controls.Add(icon);

        var valueLabel = Label(value, 20f, FontStyle.Bold, accent);
        valueLabel.AutoEllipsis = true;
        valueLabel.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(valueLabel);

        var unitLabel = Label(unit, 9f, FontStyle.Regular, Muted);
        unitLabel.AutoEllipsis = true;
        unitLabel.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(unitLabel);

        var trendLabel = Label(trend, 8.7f, FontStyle.Regular, Green);
        trendLabel.AutoEllipsis = true;
        trendLabel.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(trendLabel);

        void LayoutStatCard()
        {
            int iconSize = card.Width < 176 ? 44 : 56;
            int iconLeft = card.Width < 176 ? 14 : 18;
            int iconTop = Math.Max(42, (card.Height - iconSize) / 2 + 8);
            int textLeft = iconLeft + iconSize + (card.Width < 176 ? 10 : 16);
            int textWidth = Math.Max(70, card.Width - textLeft - 14);

            titleLabel.SetBounds(14, 12, Math.Max(80, card.Width - 28), 22);
            icon.Font = Font(iconSize > 50 ? 20f : 16f, FontStyle.Bold);
            icon.SetBounds(iconLeft, iconTop, iconSize, iconSize);

            float valueSize = value.Length > 11 ? 13f : value.Length > 7 ? 17f : 20f;
            valueLabel.Font = Font(card.Width < 176 ? Math.Min(valueSize, 16f) : valueSize, FontStyle.Bold);
            valueLabel.SetBounds(textLeft, iconTop - 2, textWidth, 30);
            unitLabel.SetBounds(textLeft, valueLabel.Bottom - 2, textWidth, 20);
            trendLabel.SetBounds(textLeft, Math.Max(unitLabel.Bottom + 6, card.Height - 30), textWidth, 20);
        }

        card.Resize += (_, _) => LayoutStatCard();
        LayoutStatCard();
        return card;
    }

    public static void ApplyFormDefaults(Form form, Size minimum)
    {
        form.Font = Font(9.5f);
        form.BackColor = Surface;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.MinimumSize = minimum;
        form.AutoScaleMode = AutoScaleMode.Dpi;
    }

    public static void AddRows(DataGridView grid, params object[] rows)
    {
        grid.AutoGenerateColumns = false;
        grid.DataSource = rows.ToList();
    }
}

internal sealed class RoundedPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 7;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = ModernUi.Border;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int BorderThickness { get; set; } = 1;

    public RoundedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var brush = new SolidBrush(Parent?.BackColor ?? ModernUi.Surface);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = ClientRectangle;
        rect.Width -= 1;
        rect.Height -= 1;

        using var path = RoundedRect(rect, Radius);
        using var brush = new SolidBrush(BackColor);
        using var pen = new Pen(BorderColor, BorderThickness);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            path.CloseFigure();
            return path;
        }

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class GradientPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color StartColor { get; set; } = ModernUi.SidebarTop;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color EndColor { get; set; } = ModernUi.SidebarBottom;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public LinearGradientMode GradientMode { get; set; } = LinearGradientMode.Vertical;

    public GradientPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = ModernUi.SidebarTop;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0)
        {
            base.OnPaintBackground(e);
            return;
        }

        using var brush = new LinearGradientBrush(ClientRectangle, StartColor, EndColor, GradientMode);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }
}

internal sealed class CircleLabel : Label
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color CircleColor { get; set; } = ModernUi.Blue;

    public CircleLabel()
    {
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(CircleColor);
        e.Graphics.FillEllipse(brush, 0, 0, Width - 1, Height - 1);
        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            ClientRectangle,
            ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class BarChartPanel : Control
{
    public List<(string Label, int Value)> Bars { get; } = new();

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BarColor { get; set; } = ModernUi.Orange;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int AxisMax { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SeriesLabel { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowValueLabels { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int GridSteps { get; set; } = 4;

    public BarChartPanel()
    {
        DoubleBuffered = true;
        BackColor = ModernUi.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var plot = new Rectangle(56, 18, Width - 76, Height - 62);
        using var axisPen = new Pen(ModernUi.Border);
        using var gridPen = new Pen(ThemeManager.IsDarkMode ? Color.FromArgb(52, 52, 58) : Color.FromArgb(233, 238, 246));
        using var textBrush = new SolidBrush(ModernUi.Muted);
        using var valueBrush = new SolidBrush(ModernUi.Text);
        using var barBrush = new SolidBrush(BarColor);

        long max = Math.Max(1, AxisMax > 0 ? AxisMax : Bars.Count == 0 ? 1 : Bars.Max(b => b.Value));
        int steps = Math.Max(1, GridSteps);
        for (int i = 0; i <= steps; i++)
        {
            int y = plot.Bottom - i * plot.Height / steps;
            e.Graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            string label = (max * i / steps).ToString("N0");
            e.Graphics.DrawString(label, ModernUi.Font(7.6f), textBrush, 0, y - 8);
        }

        e.Graphics.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        if (Bars.Count == 0)
        {
            return;
        }

        int slot = Math.Max(1, plot.Width / Bars.Count);
        int barWidth = Math.Max(16, Math.Min(34, slot - 20));
        for (int i = 0; i < Bars.Count; i++)
        {
            int barHeight = Math.Max(4, (int)(Bars[i].Value * (long)plot.Height / max));
            int x = plot.Left + i * slot + (slot - barWidth) / 2;
            int y = plot.Bottom - barHeight;
            int r = Math.Min(6, Math.Min(barWidth / 2, barHeight));
            using (var barPath = new GraphicsPath())
            {
                if (r > 1)
                {
                    int d = r * 2;
                    barPath.AddArc(x, y, d, d, 180, 90);
                    barPath.AddArc(x + barWidth - d, y, d, d, 270, 90);
                    barPath.AddLine(x + barWidth, y + r, x + barWidth, plot.Bottom);
                    barPath.AddLine(x + barWidth, plot.Bottom, x, plot.Bottom);
                    barPath.CloseFigure();
                }
                else
                {
                    barPath.AddRectangle(new Rectangle(x, y, barWidth, barHeight));
                }
                e.Graphics.FillPath(barBrush, barPath);
            }
            if (ShowValueLabels)
            {
                e.Graphics.DrawString(Bars[i].Value.ToString("N0"), ModernUi.Font(8f, FontStyle.Bold), valueBrush, x - 3, y - 18);
            }
            e.Graphics.DrawString(Bars[i].Label, ModernUi.Font(8f), textBrush, x - 4, plot.Bottom + 8);
        }

        if (!string.IsNullOrWhiteSpace(SeriesLabel))
        {
            int legendY = Height - 24;
            int legendX = Math.Max(0, Width / 2 - 80);
            e.Graphics.FillRectangle(barBrush, legendX, legendY + 3, 14, 14);
            e.Graphics.DrawString(SeriesLabel, ModernUi.Font(8.5f), textBrush, legendX + 22, legendY);
        }
    }
}

internal sealed class DonutChartPanel : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Percent { get; set; } = 0;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color AccentColor { get; set; } = ModernUi.Green;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string CenterText { get; set; } = "0";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SubText { get; set; } = "Tổng hóa đơn";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string PrimaryLabel { get; set; } = "Đã thanh toán";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string PrimaryValue { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SecondaryLabel { get; set; } = "Chưa thanh toán";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SecondaryValue { get; set; } = "";

    public DonutChartPanel()
    {
        DoubleBuffered = true;
        BackColor = ModernUi.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        int chartSize = Math.Max(80, Math.Min(Height - 28, Width / 2 - 24));
        var rect = new Rectangle(20, 16, chartSize, chartSize);

        Color trackColor = ThemeManager.IsDarkMode ? Color.FromArgb(63, 63, 70) : Color.FromArgb(214, 219, 228);
        using var bgPen = new Pen(trackColor, 24)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        using var accentPen = new Pen(AccentColor, 24)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        e.Graphics.DrawArc(bgPen, rect, -90, 360);

        int safePercent = Math.Max(0, Math.Min(100, Percent));
        if (safePercent > 0)
        {
            e.Graphics.DrawArc(accentPen, rect, -90, safePercent * 360 / 100f);
        }

        using var accentBrush = new SolidBrush(AccentColor);
        using var textBrush = new SolidBrush(ModernUi.Text);
        using var mutedBrush = new SolidBrush(ModernUi.Muted);

        var numberRect = new Rectangle(rect.Left, rect.Top + chartSize / 2 - 24, rect.Width, 28);
        e.Graphics.DrawString(CenterText, ModernUi.Font(18f, FontStyle.Bold), accentBrush, numberRect, CenterFormat());

        var subRect = new Rectangle(rect.Left, rect.Top + chartSize / 2 + 4, rect.Width, 24);
        e.Graphics.DrawString(SubText, ModernUi.Font(8.8f, FontStyle.Bold), textBrush, subRect, CenterFormat());

        int legendX = rect.Right + 40;
        int legendY = rect.Top + 34;

        DrawLegend(e.Graphics, legendX, legendY, AccentColor, PrimaryLabel, PrimaryValue);
        DrawLegend(e.Graphics, legendX, legendY + 42, Color.FromArgb(214, 219, 228), SecondaryLabel, SecondaryValue);
    }

    private static StringFormat CenterFormat() => new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center
    };

    private static void DrawLegend(Graphics graphics, int x, int y, Color color, string label, string value)
    {
        using var brush = new SolidBrush(color);
        using var textBrush = new SolidBrush(ModernUi.Text);
        using var mutedBrush = new SolidBrush(ModernUi.Muted);

        graphics.FillEllipse(brush, x, y + 4, 12, 12);
        graphics.DrawString(label, ModernUi.Font(8.8f, FontStyle.Bold), textBrush, x + 22, y - 1);

        if (!string.IsNullOrWhiteSpace(value))
        {
            graphics.DrawString(value, ModernUi.Font(8.5f), mutedBrush, x + 130, y - 1);
        }
    }
}

internal sealed class WarningTriangleControl : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TriangleColor { get; set; } = ModernUi.Orange;

    public WarningTriangleControl()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var points = new[]
        {
            new Point(Width / 2, 4),
            new Point(Width - 5, Height - 5),
            new Point(5, Height - 5)
        };
        using var brush = new SolidBrush(TriangleColor);
        e.Graphics.FillPolygon(brush, points);

        TextRenderer.DrawText(
            e.Graphics,
            "!",
            ModernUi.Font(28f, FontStyle.Bold),
            new Rectangle(0, Height / 3 - 4, Width, Height / 2),
            Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class QrPanel : Control
{
    public QrPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.None;
        using var black = new SolidBrush(Color.Black);
        using var blue = new SolidBrush(ModernUi.Blue);
        int size = Math.Min(Width, Height) - 12;
        int cell = size / 19;
        int ox = (Width - cell * 19) / 2;
        int oy = (Height - cell * 19) / 2;

        bool[,] matrix = BuildMatrix();
        for (int y = 0; y < 19; y++)
        {
            for (int x = 0; x < 19; x++)
            {
                if (matrix[x, y])
                {
                    e.Graphics.FillRectangle(black, ox + x * cell, oy + y * cell, cell, cell);
                }
            }
        }

        e.Graphics.DrawString("VIETQR", ModernUi.Font(7.5f, FontStyle.Bold), blue, ox + 4, oy - 14);
    }

    private static bool[,] BuildMatrix()
    {
        var matrix = new bool[19, 19];
        int[,] eyes = { { 0, 0 }, { 12, 0 }, { 0, 12 } };
        for (int i = 0; i < eyes.GetLength(0); i++)
        {
            int ex = eyes[i, 0];
            int ey = eyes[i, 1];
            for (int y = 0; y < 7; y++)
            {
                for (int x = 0; x < 7; x++)
                {
                    bool border = x == 0 || y == 0 || x == 6 || y == 6;
                    bool center = x >= 2 && x <= 4 && y >= 2 && y <= 4;
                    matrix[ex + x, ey + y] = border || center;
                }
            }
        }

        for (int y = 0; y < 19; y++)
        {
            for (int x = 0; x < 19; x++)
            {
                if (matrix[x, y])
                {
                    continue;
                }

                matrix[x, y] = ((x * 13 + y * 7 + x * y) % 5 == 0) || ((x + y) % 7 == 0);
            }
        }

        return matrix;
    }
}
