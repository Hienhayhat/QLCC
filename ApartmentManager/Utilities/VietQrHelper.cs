using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using Serilog;

namespace ApartmentManager.Utilities;

/// <summary>
/// Helper for generating dynamic VietQR payment images with local fallback.
/// </summary>
public static class VietQrHelper
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    private static readonly Dictionary<string, string> BankCodeMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["VIETCOMBANK"] = "VCB",
        ["VCB"] = "VCB",
        ["TECHCOMBANK"] = "TCB",
        ["TCB"] = "TCB",
        ["MB"] = "MB",
        ["MBBANK"] = "MB",
        ["BIDV"] = "BIDV",
        ["VIETINBANK"] = "ICB",
        ["ICB"] = "ICB",
        ["AGRIBANK"] = "VBA",
        ["ACB"] = "ACB",
        ["VPBANK"] = "VPB",
        ["VPB"] = "VPB",
        ["TPBANK"] = "TPB",
        ["TPB"] = "TPB",
        ["SACOMBANK"] = "STB",
        ["STB"] = "STB",
        ["VIB"] = "VIB",
        ["SHB"] = "SHB",
        ["HDBANK"] = "HDB",
        ["OCB"] = "OCB",
        ["MSB"] = "MSB"
    };

    public static string ResolveBankCode(string? bankName)
    {
        if (string.IsNullOrWhiteSpace(bankName))
        {
            return "MB";
        }

        string trimmed = bankName.Trim();
        if (BankCodeMap.TryGetValue(trimmed, out string? exact))
        {
            return exact;
        }

        foreach (var pair in BankCodeMap)
        {
            if (trimmed.Contains(pair.Key, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return trimmed.Replace(" ", string.Empty);
    }

    public static string BuildVietQrUrl(
        string? bankName,
        string? accountNumber,
        decimal amount,
        string addInfo,
        string? accountName = null)
    {
        string bankCode = ResolveBankCode(bankName);
        string safeAccount = string.IsNullOrWhiteSpace(accountNumber) ? "0000000000" : accountNumber.Trim();
        long roundedAmount = Math.Max(0, (long)Math.Round(amount, MidpointRounding.AwayFromZero));

        string url = $"https://img.vietqr.io/image/{Uri.EscapeDataString(bankCode)}-{Uri.EscapeDataString(safeAccount)}-compact2.png?amount={roundedAmount}&addInfo={Uri.EscapeDataString(addInfo)}";
        if (!string.IsNullOrWhiteSpace(accountName))
        {
            url += $"&accountName={Uri.EscapeDataString(accountName.Trim())}";
        }

        return url;
    }

    public static async Task LoadQrIntoPictureBoxAsync(
        PictureBox pictureBox,
        string? bankName,
        string? accountNumber,
        decimal amount,
        string addInfo,
        string? accountName,
        string? fallbackImagePath)
    {
        if (pictureBox.IsDisposed)
        {
            return;
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(accountNumber) && amount > 0)
            {
                string url = BuildVietQrUrl(bankName, accountNumber, amount, addInfo, accountName);
                byte[] bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
                using var ms = new MemoryStream(bytes);
                using var downloaded = Image.FromStream(ms);
                var bitmap = new Bitmap(downloaded);

                if (pictureBox.IsDisposed)
                {
                    bitmap.Dispose();
                    return;
                }

                pictureBox.BeginInvoke(() =>
                {
                    if (pictureBox.IsDisposed)
                    {
                        bitmap.Dispose();
                        return;
                    }

                    var old = pictureBox.Image;
                    pictureBox.Image = bitmap;
                    old?.Dispose();
                });
                return;
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Dynamic VietQR fetch failed; falling back to local QR image");
        }

        if (!string.IsNullOrWhiteSpace(fallbackImagePath) && File.Exists(fallbackImagePath) && !pictureBox.IsDisposed)
        {
            try
            {
                using var loaded = Image.FromFile(fallbackImagePath);
                var fallbackBitmap = new Bitmap(loaded);
                if (pictureBox.IsDisposed)
                {
                    fallbackBitmap.Dispose();
                    return;
                }

                void AssignFallback()
                {
                    if (pictureBox.IsDisposed)
                    {
                        fallbackBitmap.Dispose();
                        return;
                    }

                    var old = pictureBox.Image;
                    pictureBox.Image = fallbackBitmap;
                    old?.Dispose();
                }

                if (pictureBox.InvokeRequired)
                {
                    pictureBox.BeginInvoke(AssignFallback);
                }
                else
                {
                    AssignFallback();
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Fallback QR image load failed");
            }
        }
    }
}
