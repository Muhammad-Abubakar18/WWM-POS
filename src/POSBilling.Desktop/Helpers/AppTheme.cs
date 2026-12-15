using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;

namespace POSBilling.Desktop.Helpers;

/// <summary>
/// Central theme engine for HS fitness &amp; sports.
/// Supports Light (White middle + Navy/Beige shell) and Dark (Deep Navy + Warm Beige) modes.
/// </summary>
public static class AppTheme
{
    private static readonly string ThemeSettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "POSBilling", "theme.json");

    public static bool IsDarkMode { get; private set; } = false;
    public static event Action<bool>? OnThemeChanged;

    // ── Brand Shell Tokens (Navy & Warm Beige) ────────────────────────────────

    /// <summary>Deep Navy primary shell/login background (#1F2A44)</summary>
    public static Color NavyPrimary { get; private set; } = ColorFromHex("#1F2A44");

    /// <summary>Elevated Navy surface (#263352)</summary>
    public static Color NavyPanel { get; private set; } = ColorFromHex("#263352");

    /// <summary>Navy card/button surface (#2C3B5E)</summary>
    public static Color NavyCard { get; private set; } = ColorFromHex("#2C3B5E");

    /// <summary>Navy border (#35456B)</summary>
    public static Color NavyBorder { get; private set; } = ColorFromHex("#35456B");

    /// <summary>Secondary background / headings &amp; buttons on navy — Warm Beige (#E8DCC8)</summary>
    public static Color SecondaryBackground { get; private set; } = ColorFromHex("#E8DCC8");

    /// <summary>Muted text on navy surfaces</summary>
    public static Color TextMutedOnNavy { get; private set; } = ColorFromHex("#B8B4AC");

    /// <summary>Body text on warm beige surfaces (#1F2A44)</summary>
    public static Color TextOnBeige { get; private set; } = ColorFromHex("#1F2A44");

    // ── Content Area Palette (Light / Dark Dynamic) ───────────────────────────

    /// <summary>Middle screen / content window background</summary>
    public static Color BackgroundDark { get; private set; } = Color.White;

    /// <summary>Content panel background</summary>
    public static Color BackgroundPanel { get; private set; } = Color.White;

    /// <summary>Card/widget surface</summary>
    public static Color BackgroundCard { get; private set; } = ColorFromHex("#F8FAFC");

    /// <summary>Input field background</summary>
    public static Color BackgroundInput { get; private set; } = Color.White;

    /// <summary>Primary action accent</summary>
    public static Color AccentPrimary { get; private set; } = ColorFromHex("#1F2A44");

    /// <summary>Accent hover state</summary>
    public static Color AccentHover { get; private set; } = ColorFromHex("#2C3B5E");

    /// <summary>Success / positive actions</summary>
    public static Color AccentSuccess { get; private set; } = ColorFromHex("#0F7B3F");

    /// <summary>Warning / caution</summary>
    public static Color AccentWarning { get; private set; } = ColorFromHex("#E17B3A");

    /// <summary>Error / danger</summary>
    public static Color AccentDanger { get; private set; } = ColorFromHex("#D32F2F");

    /// <summary>Primary text</summary>
    public static Color TextPrimary { get; private set; } = ColorFromHex("#1F2A44");

    /// <summary>Secondary / dimmed text</summary>
    public static Color TextSecondary { get; private set; } = ColorFromHex("#526075");

    /// <summary>Muted / placeholder text</summary>
    public static Color TextMuted { get; private set; } = ColorFromHex("#8A94A6");

    /// <summary>Button text on primary buttons</summary>
    public static Color TextOnAccent { get; private set; } = ColorFromHex("#E8DCC8");

    /// <summary>Default border</summary>
    public static Color BorderDefault { get; private set; } = ColorFromHex("#E2E8F0");

    /// <summary>Focused border</summary>
    public static Color BorderFocus { get; private set; } = ColorFromHex("#1F2A44");

    public static void LoadSavedTheme()
    {
        try
        {
            if (File.Exists(ThemeSettingsPath))
            {
                var json = File.ReadAllText(ThemeSettingsPath);
                var data = JsonSerializer.Deserialize<ThemePreference>(json);
                if (data != null)
                {
                    ApplyPalette(data.IsDarkMode);
                }
            }
        }
        catch { }
    }

    public static void SetDarkMode(bool isDark)
    {
        ApplyPalette(isDark);
        try
        {
            var dir = Path.GetDirectoryName(ThemeSettingsPath)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(ThemeSettingsPath, JsonSerializer.Serialize(new ThemePreference(isDark)));
        }
        catch { }

        OnThemeChanged?.Invoke(isDark);
    }

    private static void ApplyPalette(bool isDark)
    {
        IsDarkMode = isDark;

        if (isDark)
        {
            NavyPrimary = ColorFromHex("#0B1120");
            NavyPanel = ColorFromHex("#111A2E");
            NavyCard = ColorFromHex("#1B2742");
            NavyBorder = ColorFromHex("#283759");
            SecondaryBackground = ColorFromHex("#E8DCC8");
            TextMutedOnNavy = ColorFromHex("#94A3B8");
            TextOnBeige = ColorFromHex("#0F172A");

            BackgroundDark = ColorFromHex("#0F172A");
            BackgroundPanel = ColorFromHex("#162036");
            BackgroundCard = ColorFromHex("#1E2B45");
            BackgroundInput = ColorFromHex("#11192C");

            AccentPrimary = ColorFromHex("#E8DCC8");
            AccentHover = ColorFromHex("#D9C9AE");
            AccentSuccess = ColorFromHex("#34D399");
            AccentWarning = ColorFromHex("#FBBF24");
            AccentDanger = ColorFromHex("#F87171");

            TextPrimary = ColorFromHex("#F1F5F9");
            TextSecondary = ColorFromHex("#94A3B8");
            TextMuted = ColorFromHex("#64748B");
            TextOnAccent = ColorFromHex("#0F172A");
            BorderDefault = ColorFromHex("#2B3B5C");
            BorderFocus = ColorFromHex("#E8DCC8");
        }
        else
        {
            NavyPrimary = ColorFromHex("#1F2A44");
            NavyPanel = ColorFromHex("#263352");
            NavyCard = ColorFromHex("#2C3B5E");
            NavyBorder = ColorFromHex("#35456B");
            SecondaryBackground = ColorFromHex("#E8DCC8");
            TextMutedOnNavy = ColorFromHex("#B8B4AC");
            TextOnBeige = ColorFromHex("#1F2A44");

            BackgroundDark = Color.White;
            BackgroundPanel = Color.White;
            BackgroundCard = ColorFromHex("#F8FAFC");
            BackgroundInput = Color.White;

            AccentPrimary = ColorFromHex("#1F2A44");
            AccentHover = ColorFromHex("#2C3B5E");
            AccentSuccess = ColorFromHex("#0F7B3F");
            AccentWarning = ColorFromHex("#E17B3A");
            AccentDanger = ColorFromHex("#D32F2F");

            TextPrimary = ColorFromHex("#1F2A44");
            TextSecondary = ColorFromHex("#526075");
            TextMuted = ColorFromHex("#8A94A6");
            TextOnAccent = ColorFromHex("#E8DCC8");
            BorderDefault = ColorFromHex("#E2E8F0");
            BorderFocus = ColorFromHex("#1F2A44");
        }
    }

    private sealed record ThemePreference(bool IsDarkMode);

    // ── Fonts ─────────────────────────────────────────────────────────────────

    private const string FontFamily = "Segoe UI Variable"; // System fallback is Segoe UI

    public static readonly Font FontDisplay = new Font(FontFamily, 24f, FontStyle.Bold);
    public static readonly Font FontTitle = new Font(FontFamily, 14f, FontStyle.Bold);
    public static readonly Font FontHeading = new Font(FontFamily, 12f, FontStyle.Bold);
    public static readonly Font FontBody = new Font(FontFamily, 10f, FontStyle.Regular);
    public static readonly Font FontBodyBold = new Font(FontFamily, 10f, FontStyle.Bold);
    public static readonly Font FontSmall = new Font(FontFamily, 9f, FontStyle.Regular);
    public static readonly Font FontCaption = new Font(FontFamily, 8f, FontStyle.Regular);
    public static readonly Font FontButton = new Font(FontFamily, 10f, FontStyle.Bold);
    public static readonly Font FontInput = new Font(FontFamily, 10.5f, FontStyle.Regular);

    // ── Control Styling Helpers ───────────────────────────────────────────────

    /// <summary>Applies the active theme to a Form and its native inputs recursively.</summary>
    public static void ApplyTheme(Form form)
    {
        form.BackColor = BackgroundDark;
        form.ForeColor = TextPrimary;
        form.Font = FontBody;
        ApplyDarkInputsRecursive(form);
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string? pszSubAppName, string? pszSubIdList);

    private static void ApplyNativeDarkTheme(Control control, string themeName = "DarkMode_Explorer")
    {
        if (!IsDarkMode) return;
        try
        {
            void Apply()
            {
                try { if (!control.IsDisposed && control.IsHandleCreated) SetWindowTheme(control.Handle, themeName, null); } catch { }
            }

            if (control.IsHandleCreated) Apply();
            else control.HandleCreated += (_, _) => Apply();
        }
        catch { }
    }

    private static void StyleDataGridViewForDarkMode(DataGridView dgv)
    {
        // Prevent column headers from flashing beige with white text when a cell/row is selected
        dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = dgv.ColumnHeadersDefaultCellStyle.BackColor;
        dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = dgv.ColumnHeadersDefaultCellStyle.ForeColor;

        if (dgv.DefaultCellStyle.SelectionBackColor == AccentPrimary ||
            dgv.DefaultCellStyle.SelectionBackColor == SecondaryBackground)
        {
            dgv.DefaultCellStyle.SelectionForeColor = TextOnAccent;
        }

        ApplyNativeDarkTheme(dgv, "DarkMode_Explorer");

        void StyleButtonColumn(DataGridViewColumn col)
        {
            if (col is not DataGridViewButtonColumn btnCol) return;

            btnCol.FlatStyle = FlatStyle.Flat;
            string label = $"{btnCol.HeaderText} {btnCol.Text} {btnCol.Name}".ToLowerInvariant();

            if (label.Contains("cancel") || label.Contains("delete") || label.Contains("remove"))
            {
                btnCol.DefaultCellStyle.BackColor = ColorFromHex("#3B1D2A");
                btnCol.DefaultCellStyle.ForeColor = ColorFromHex("#FCA5A5");
                btnCol.DefaultCellStyle.SelectionBackColor = ColorFromHex("#991B1B");
                btnCol.DefaultCellStyle.SelectionForeColor = Color.White;
            }
            else if (label.Contains("settle") || label.Contains("pay") || label.Contains("clear"))
            {
                btnCol.DefaultCellStyle.BackColor = ColorFromHex("#163830");
                btnCol.DefaultCellStyle.ForeColor = ColorFromHex("#6EE7B7");
                btnCol.DefaultCellStyle.SelectionBackColor = ColorFromHex("#0F766E");
                btnCol.DefaultCellStyle.SelectionForeColor = Color.White;
            }
            else
            {
                btnCol.DefaultCellStyle.BackColor = ColorFromHex("#243452");
                btnCol.DefaultCellStyle.ForeColor = SecondaryBackground;
                btnCol.DefaultCellStyle.SelectionBackColor = NavyPrimary;
                btnCol.DefaultCellStyle.SelectionForeColor = SecondaryBackground;
            }
        }

        foreach (DataGridViewColumn col in dgv.Columns)
        {
            StyleButtonColumn(col);
        }

        dgv.ColumnAdded += (_, args) =>
        {
            if (IsDarkMode) StyleButtonColumn(args.Column);
        };
    }

    /// <summary>
    /// Recursively styles native WinForms input controls (TextBox, ComboBox, NumericUpDown, DataGridView)
    /// so no stark white light-mode boxes or unreadable headers bleed through in Dark Mode.
    /// </summary>
    private static bool IsDarkColor(Color color)
    {
        if (color.IsEmpty || color.A == 0) return false;
        double luminance = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
        return luminance < 0.55;
    }

    public static void EnsureGridHeaderContrast(DataGridView dgv)
    {
        dgv.EnableHeadersVisualStyles = false;
        var hdr = dgv.ColumnHeadersDefaultCellStyle;

        if (IsDarkColor(hdr.BackColor))
        {
            hdr.ForeColor = SecondaryBackground;
            hdr.SelectionBackColor = hdr.BackColor;
            hdr.SelectionForeColor = SecondaryBackground;
        }
        else
        {
            // Prevent WinForms from painting a dark/navy SelectionBackColor behind dark ForeColor
            if (hdr.SelectionBackColor.IsEmpty || IsDarkColor(hdr.SelectionBackColor))
            {
                hdr.SelectionBackColor = NavyPrimary;
                hdr.SelectionForeColor = SecondaryBackground;
            }
            else
            {
                hdr.SelectionBackColor = hdr.BackColor;
                hdr.SelectionForeColor = hdr.ForeColor;
            }
        }
    }

    public static void ApplyDarkInputsRecursive(Control root)
    {
        if (!IsDarkMode)
        {
            foreach (Control c in root.Controls)
            {
                if (c is DataGridView dgv)
                    EnsureGridHeaderContrast(dgv);
                if (c.HasChildren)
                    ApplyDarkInputsRecursive(c);
            }
            return;
        }

        if (root is ScrollableControl)
            ApplyNativeDarkTheme(root, "DarkMode_Explorer");

        foreach (Control c in root.Controls)
        {
            switch (c)
            {
                case TextBox tb:
                    tb.BackColor = BackgroundInput;
                    tb.ForeColor = TextPrimary;
                    if (tb.BorderStyle == BorderStyle.Fixed3D)
                        tb.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ComboBox cb:
                    cb.BackColor = BackgroundInput;
                    cb.ForeColor = TextPrimary;
                    cb.FlatStyle = FlatStyle.Flat;
                    ApplyNativeDarkTheme(cb, "DarkMode_CFD");
                    break;
                case NumericUpDown nud:
                    nud.BackColor = BackgroundInput;
                    nud.ForeColor = TextPrimary;
                    nud.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case DateTimePicker dtp:
                    dtp.CalendarMonthBackground = BackgroundCard;
                    dtp.CalendarForeColor = TextPrimary;
                    dtp.CalendarTitleBackColor = NavyPrimary;
                    dtp.CalendarTitleForeColor = SecondaryBackground;
                    ApplyNativeDarkTheme(dtp, "DarkMode_Explorer");
                    break;
                case DataGridView dgv:
                    StyleDataGridViewForDarkMode(dgv);
                    EnsureGridHeaderContrast(dgv);
                    break;
                case ScrollableControl sc:
                    ApplyNativeDarkTheme(sc, "DarkMode_Explorer");
                    break;
            }

            if (c.HasChildren)
            {
                ApplyDarkInputsRecursive(c);
            }
        }
    }

    /// <summary>
    /// Styles a TextBox to match the light theme with custom border painting.
    /// Returns a Panel wrapper that draws the border.
    /// </summary>
    public static Panel WrapInputPanel(TextBox textBox, string placeholder = "")
    {
        textBox.BorderStyle = BorderStyle.None;
        textBox.BackColor = BackgroundInput;
        textBox.ForeColor = TextPrimary;
        textBox.Font = FontInput;
        textBox.Margin = new Padding(0);

        if (!string.IsNullOrEmpty(placeholder))
            SetPlaceholder(textBox, placeholder);

        var wrapper = new Panel
        {
            BackColor = BackgroundInput,
            Height = 44
        };

        // Do not use Dock.Fill for single-line textboxes to avoid clipping issues.
        // Instead, manually center it vertically when the wrapper resizes.
        void UpdateTextBoxBounds()
        {
            textBox.Width = wrapper.Width - 24; // 12px padding on each side
            textBox.Location = new Point(12, (wrapper.Height - textBox.Height) / 2);
        }

        wrapper.Resize += (s, e) => UpdateTextBoxBounds();
        UpdateTextBoxBounds(); // Initial position

        wrapper.Controls.Add(textBox);
        wrapper.Click += (s, e) => textBox.Focus();
        wrapper.GotFocus += (s, e) => textBox.Focus();
        wrapper.Paint += (s, e) =>
        {
            var panel = (Panel)s!;
            bool isFocused = textBox.Focused;
            using var pen = new Pen(isFocused ? BorderFocus : BorderDefault, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };

        textBox.GotFocus += (s, e) => wrapper.Invalidate();
        textBox.LostFocus += (s, e) => wrapper.Invalidate();

        return wrapper;
    }

    /// <summary>Styles a primary action button (accent colored).</summary>
    public static void StylePrimaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = AccentPrimary;
        btn.ForeColor = TextOnAccent;
        btn.Font = FontButton;
        btn.Cursor = Cursors.Hand;
        btn.Height = 44;
        btn.TextAlign = ContentAlignment.MiddleCenter;

        btn.MouseEnter += (s, e) => btn.BackColor = AccentHover;
        btn.MouseLeave += (s, e) => btn.BackColor = AccentPrimary;
    }

    /// <summary>Styles a button with a custom background color and dynamic hover effect.</summary>
    public static void StyleCustomColorButton(Button btn, Color backColor)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = backColor;
        btn.ForeColor = Color.White;
        btn.Font = FontButton;
        btn.Cursor = Cursors.Hand;
        btn.Height = 44;
        btn.TextAlign = ContentAlignment.MiddleCenter;

        // Darken the color slightly for hover
        int r = Math.Max(0, backColor.R - 30);
        int g = Math.Max(0, backColor.G - 30);
        int b = Math.Max(0, backColor.B - 30);
        Color hoverColor = Color.FromArgb(r, g, b);

        btn.MouseEnter += (s, e) => btn.BackColor = hoverColor;
        btn.MouseLeave += (s, e) => btn.BackColor = backColor;
    }

    /// <summary>Styles a secondary / ghost button.</summary>
    public static void StyleSecondaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderColor = BorderDefault;
        btn.FlatAppearance.BorderSize = 1;
        btn.BackColor = BackgroundCard;
        btn.ForeColor = TextSecondary;
        btn.Font = FontButton;
        btn.Cursor = Cursors.Hand;
        btn.Height = 44;
        btn.TextAlign = ContentAlignment.MiddleCenter;

        btn.MouseEnter += (s, e) =>
        {
            btn.BackColor = IsDarkMode ? ColorFromHex("#34456E") : ColorFromHex("#EEF2F6");
            btn.ForeColor = TextPrimary;
        };
        btn.MouseLeave += (s, e) =>
        {
            btn.BackColor = BackgroundCard;
            btn.ForeColor = TextSecondary;
        };
    }

    /// <summary>Styles a danger button (logout, delete).</summary>
    public static void StyleDangerButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = AccentDanger;
        btn.ForeColor = Color.White;
        btn.Font = FontButton;
        btn.Cursor = Cursors.Hand;
        btn.Height = 44;

        btn.MouseEnter += (s, e) => btn.BackColor = Color.FromArgb(220, 38, 38);
        btn.MouseLeave += (s, e) => btn.BackColor = AccentDanger;
    }

    /// <summary>Styles a DataGridView.</summary>
    public static void StyleDataGridView(DataGridView grid)
    {
        grid.BackgroundColor = BackgroundCard;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.DefaultCellStyle.SelectionBackColor = SecondaryBackground;
        grid.DefaultCellStyle.SelectionForeColor = TextOnBeige;
        grid.DefaultCellStyle.BackColor = BackgroundCard;
        grid.DefaultCellStyle.ForeColor = TextPrimary;
        grid.DefaultCellStyle.Font = FontBody;

        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = NavyPrimary;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.SecondaryBackground;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = NavyPrimary;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = AppTheme.SecondaryBackground;
        grid.ColumnHeadersDefaultCellStyle.Font = FontBodyBold;
        grid.EnableHeadersVisualStyles = false;

        grid.GridColor = BorderDefault;
        grid.RowHeadersVisible = false;
        grid.RowTemplate.Height = 40;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    }

    /// <summary>Creates a separator line.</summary>
    public static Panel CreateSeparator(bool horizontal = true)
    {
        return new Panel
        {
            BackColor = BorderDefault,
            Height = horizontal ? 1 : 0,
            Width = horizontal ? 0 : 1,
            Dock = horizontal ? DockStyle.Top : DockStyle.Left,
            Margin = new Padding(0, 8, 0, 8)
        };
    }

    // ── Private Helpers ───────────────────────────────────────────────────────

    public static Color ColorFromHex(string hex)
    {
        hex = hex.TrimStart('#');
        return Color.FromArgb(
            Convert.ToInt32(hex[..2], 16),
            Convert.ToInt32(hex[2..4], 16),
            Convert.ToInt32(hex[4..6], 16));
    }

    private static void SetPlaceholder(TextBox textBox, string placeholder)
    {
        textBox.PlaceholderText = placeholder;
    }
}
