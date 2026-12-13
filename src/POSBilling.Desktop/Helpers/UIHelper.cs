namespace POSBilling.Desktop.Helpers;

/// <summary>Centralised UI helper methods shared across all forms.</summary>
public static class UIHelper
{
    public static void ShowError(string message, string title = "Error")
        => MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static void ShowSuccess(string message, string title = "Success")
        => MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static void ShowInfo(string message, string title = "Information")
        => MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(string message, string title = "Confirm")
        => MessageBox.Show(message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question)
           == DialogResult.Yes;

    public static void ShowWarning(string message, string title = "Warning")
        => MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static string CurrencySymbol { get; set; } = "PKR";

    /// <summary>Formats a decimal as currency using the configured symbol.</summary>
    public static string FormatCurrency(decimal value, string? symbol = null)
    {
        var s = symbol ?? CurrencySymbol;
        return (value % 1 == 0) ? $"{s} {value:N0}" : $"{s} {value:N2}";
    }

    private static Icon? _cachedIcon;

    public static Icon? AppIcon
    {
        get
        {
            if (_cachedIcon != null) return _cachedIcon;

            try
            {
                var icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo", "WWM-logo.ico");
                if (!File.Exists(icoPath))
                {
                    icoPath = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "assets", "logo", "WWM-logo.ico"));
                }
                if (File.Exists(icoPath))
                {
                    _cachedIcon = new Icon(icoPath);
                    return _cachedIcon;
                }
            }
            catch { }

            try
            {
                var exePath = Application.ExecutablePath;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    var exeIcon = Icon.ExtractAssociatedIcon(exePath);
                    if (exeIcon != null)
                    {
                        _cachedIcon = (Icon)exeIcon.Clone();
                        return _cachedIcon;
                    }
                }
            }
            catch { }

            return null;
        }
    }
}
