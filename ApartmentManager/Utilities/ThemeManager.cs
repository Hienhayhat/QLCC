using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using Serilog;

namespace ApartmentManager.Utilities;

/// <summary>
/// Centralized Light/Dark theme state manager with persistence and live form propagation.
/// </summary>
public static class ThemeManager
{
    private const string RegistryPath = @"Software\ApartmentManager\UI";
    private const string RegistryKeyName = "Theme";

    private static bool _isDarkMode;
    private static bool _loaded;

    public static event EventHandler? ThemeChanged;

    public static bool IsDarkMode
    {
        get
        {
            if (!_loaded)
            {
                LoadSavedTheme();
            }
            return _isDarkMode;
        }
    }

    public static Color Surface => IsDarkMode ? Color.FromArgb(24, 24, 27) : Color.FromArgb(246, 248, 252);
    public static Color Card => IsDarkMode ? Color.FromArgb(39, 39, 42) : Color.White;
    public static Color Border => IsDarkMode ? Color.FromArgb(63, 63, 70) : Color.FromArgb(216, 225, 236);
    public static Color HeaderSurface => IsDarkMode ? Color.FromArgb(32, 32, 36) : Color.FromArgb(245, 248, 252);
    public static Color Text => IsDarkMode ? Color.FromArgb(244, 244, 245) : Color.FromArgb(30, 41, 59);
    public static Color Muted => IsDarkMode ? Color.FromArgb(161, 161, 170) : Color.FromArgb(100, 116, 139);
    public static Color InputBack => IsDarkMode ? Color.FromArgb(30, 30, 34) : Color.White;
    public static Color GridAltRow => IsDarkMode ? Color.FromArgb(46, 46, 51) : Color.FromArgb(250, 252, 255);
    public static Color GridSelect => IsDarkMode ? Color.FromArgb(30, 58, 95) : Color.FromArgb(217, 232, 252);
    public static Color LightBlue => IsDarkMode ? Color.FromArgb(30, 58, 100) : Color.FromArgb(232, 241, 255);
    public static Color Navy => IsDarkMode ? Color.FromArgb(15, 23, 42) : Color.FromArgb(0, 48, 104);
    public static Color Navy2 => IsDarkMode ? Color.FromArgb(22, 33, 58) : Color.FromArgb(0, 60, 130);
    public static Color SidebarTop => IsDarkMode ? Color.FromArgb(12, 18, 34) : Color.FromArgb(2, 36, 82);
    public static Color SidebarBottom => IsDarkMode ? Color.FromArgb(17, 24, 39) : Color.FromArgb(0, 52, 112);

    public static void LoadSavedTheme()
    {
        _loaded = true;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            string? value = key?.GetValue(RegistryKeyName)?.ToString();
            _isDarkMode = string.Equals(value, "Dark", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Could not load saved UI theme from Registry; defaulting to Light.");
            _isDarkMode = false;
        }
    }

    public static void SetDarkMode(bool darkMode)
    {
        _loaded = true;
        if (_isDarkMode == darkMode)
        {
            return;
        }

        _isDarkMode = darkMode;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
            key?.SetValue(RegistryKeyName, _isDarkMode ? "Dark" : "Light");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not persist UI theme preference.");
        }

        foreach (Form openForm in Application.OpenForms)
        {
            if (!openForm.IsDisposed)
            {
                ApplyToOpenDialog(openForm);
            }
        }

        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void ToggleTheme() => SetDarkMode(!IsDarkMode);

    public static void ApplyToOpenDialog(Control root)
    {
        if (root is Form form && form.Name != "FrmMainDashboard")
        {
            form.BackColor = Surface;
            form.ForeColor = Text;
        }

        foreach (Control child in root.Controls)
        {
            if (child is DataGridView grid)
            {
                grid.BackgroundColor = Card;
                grid.GridColor = Border;
                grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderSurface;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
                grid.DefaultCellStyle.BackColor = Card;
                grid.DefaultCellStyle.ForeColor = Text;
                grid.DefaultCellStyle.SelectionBackColor = GridSelect;
                grid.DefaultCellStyle.SelectionForeColor = Text;
                grid.AlternatingRowsDefaultCellStyle.BackColor = GridAltRow;
            }
            else if (child is TextBox tb)
            {
                tb.BackColor = InputBack;
                tb.ForeColor = Text;
            }
            else if (child is ComboBox cb)
            {
                cb.BackColor = InputBack;
                cb.ForeColor = Text;
                cb.FlatStyle = IsDarkMode ? FlatStyle.Flat : FlatStyle.Standard;
            }
            else if (child is NumericUpDown num)
            {
                num.BackColor = InputBack;
                num.ForeColor = Text;
            }
            else if (child.HasChildren)
            {
                ApplyToOpenDialog(child);
            }
        }
    }
}
