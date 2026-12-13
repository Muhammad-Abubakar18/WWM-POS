using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Products;

public record GeneratedVariantModel(
    string Color,
    string Size,
    decimal PurchaseCost,
    decimal SellingPrice,
    int Stock,
    int MinStock,
    string Sku
);

public sealed class BulkVariantMatrixDialog : Form
{
    public List<GeneratedVariantModel> GeneratedVariants { get; private set; } = new();

    private readonly string _unit;
    private readonly decimal _defaultCost;
    private readonly decimal _defaultPrice;

    private TextBox _txtColors = null!;
    private TextBox _txtSizes = null!;
    private TextBox _txtCost = null!;
    private TextBox _txtPrice = null!;
    private NumericUpDown _numStock = null!;
    private NumericUpDown _numMinStock = null!;
    private TextBox _txtSkuPrefix = null!;
    private Label _lblSummaryPreview = null!;
    private Button _btnGenerate = null!;

    private readonly string[] _commonColors = new[]
    {
        "Black", "White", "Red", "Blue", "Navy", "Green", "Yellow",
        "Grey", "Orange", "Purple", "Pink", "Maroon", "Brown", "Gold", "Silver"
    };

    public BulkVariantMatrixDialog(string unit, decimal defaultCost, decimal defaultPrice)
    {
        _unit = string.IsNullOrWhiteSpace(unit) ? "Pcs" : unit.Trim();
        _defaultCost = Math.Max(0m, defaultCost);
        _defaultPrice = Math.Max(0m, defaultPrice);

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "⚡ Bulk Variant Matrix Generator — Multi-Variant Creation";
        Size = new Size(740, 720);
        MinimumSize = new Size(680, 640);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(20, 16, 20, 16)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F)); // Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Content
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F)); // Footer

        // 1. Header
        var pnlHeader = new Panel { Dock = DockStyle.Fill };
        var lblTitle = new Label
        {
            Text = "⚡ Bulk Matrix Variant Generator (Colors × Sizes)",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Select or type multiple colors and sizes to generate all variant combinations automatically.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 28),
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSubtitle);

        // 2. Scrollable Content Area
        var scrollPnl = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 4, 10, 4) };
        var mainContent = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        // ── Card 1: Colors Selection ──
        var cardColors = BuildSectionCard("🎨  1. Colors Selection (e.g. Black, Red, Blue)");
        var pnlColorPills = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 4, 0, 8)
        };

        foreach (var col in _commonColors)
        {
            var btnPill = new Button
            {
                Text = "+ " + col,
                Tag = col,
                Height = 28,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 6)
            };
            AppTheme.StyleSecondaryButton(btnPill);
            btnPill.Click += (s, e) => ToggleColorPill(col);
            pnlColorPills.Controls.Add(btnPill);
        }

        var lblColorManual = new Label
        {
            Text = "Or type custom colors (comma or slash separated):",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 20
        };

        _txtColors = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            PlaceholderText = "e.g. Black, Red, Blue, Navy, White"
        };
        _txtColors.TextChanged += (s, e) => UpdatePreview();

        cardColors.Controls.Add(_txtColors);
        cardColors.Controls.Add(lblColorManual);
        cardColors.Controls.Add(pnlColorPills);

        // ── Card 2: Sizes / Weights Selection ──
        var cardSizes = BuildSectionCard($"📏  2. Sizes / Measurements Selection (Unit: {_unit})");
        var pnlSizePresets = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 4, 0, 8)
        };

        AddPresetButton(pnlSizePresets, "👕 Standard (S, M, L, XL, XXL)", "S, M, L, XL, XXL");
        AddPresetButton(pnlSizePresets, "👶 Kids (26, 28, 30, 32, 34)", "26, 28, 30, 32, 34");
        AddPresetButton(pnlSizePresets, "👟 Shoes (39-44)", "39, 40, 41, 42, 43, 44");

        var uLower = _unit.ToLowerInvariant();
        if (uLower == "kg" || uLower.Contains("kilo"))
        {
            AddPresetButton(pnlSizePresets, "🏋️ Weights (1, 2.5, 5, 10, 15, 20 Kg)", "1 Kg, 2.5 Kg, 5 Kg, 7.5 Kg, 10 Kg, 15 Kg, 20 Kg");
        }
        else if (uLower == "ft" || uLower.Contains("foot") || uLower.Contains("feet"))
        {
            AddPresetButton(pnlSizePresets, "📐 Lengths (3-8 Ft)", "3 Ft, 4 Ft, 5 Ft, 6 Ft, 7 Ft, 8 Ft");
        }
        else if (uLower == "box" || uLower == "pack" || uLower == "set" || uLower == "pair")
        {
            AddPresetButton(pnlSizePresets, $"📦 Pack Sizes ({_unit})", $"Pack of 1, Pack of 3, Pack of 6, Pack of 12");
        }

        var lblSizeManual = new Label
        {
            Text = "Or type custom sizes / weights (comma separated):",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 20
        };

        _txtSizes = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            PlaceholderText = "e.g. S, M, L, XL or 2.5 Kg, 5 Kg, 10 Kg"
        };
        _txtSizes.TextChanged += (s, e) => UpdatePreview();

        cardSizes.Controls.Add(_txtSizes);
        cardSizes.Controls.Add(lblSizeManual);
        cardSizes.Controls.Add(pnlSizePresets);

        // ── Card 3: Inventory & Pricing Defaults ──
        var cardDefaults = BuildSectionCard("⚙️  3. Variant Defaults (Stock, Price & SKU)");
        var tblDefaults = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 5,
            RowCount = 2,
            Height = 64
        };
        tblDefaults.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        tblDefaults.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        tblDefaults.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        tblDefaults.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        tblDefaults.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));

        tblDefaults.Controls.Add(new Label { Text = "Cost Price (PKR)", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill }, 0, 0);
        tblDefaults.Controls.Add(new Label { Text = "Selling Price (PKR) *", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill }, 1, 0);
        tblDefaults.Controls.Add(new Label { Text = "Stock Qty", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill }, 2, 0);
        tblDefaults.Controls.Add(new Label { Text = "Min Alert", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill }, 3, 0);
        tblDefaults.Controls.Add(new Label { Text = "SKU Prefix (opt)", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill }, 4, 0);

        _txtCost = new TextBox { Text = _defaultCost.ToString("0.##"), Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundInput, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold };
        _txtPrice = new TextBox { Text = _defaultPrice.ToString("0.##"), Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundInput, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold };
        _numStock = new NumericUpDown { Minimum = 0, Maximum = 99999, Value = 10, Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundInput, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold };
        _numMinStock = new NumericUpDown { Minimum = 0, Maximum = 99999, Value = 2, Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundInput, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold };
        _txtSkuPrefix = new TextBox { PlaceholderText = "e.g. TSHIRT", Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundInput, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBody };

        tblDefaults.Controls.Add(_txtCost, 0, 1);
        tblDefaults.Controls.Add(_txtPrice, 1, 1);
        tblDefaults.Controls.Add(_numStock, 2, 1);
        tblDefaults.Controls.Add(_numMinStock, 3, 1);
        tblDefaults.Controls.Add(_txtSkuPrefix, 4, 1);

        cardDefaults.Controls.Add(tblDefaults);

        // ── Card 4: Preview Card ──
        var cardPreview = BuildSectionCard("📊  4. Matrix Combination Preview");
        _lblSummaryPreview = new Label
        {
            Text = "Please specify at least one Color or Size to see the combination preview.",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentWarning,
            Dock = DockStyle.Fill,
            Height = 38,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cardPreview.Controls.Add(_lblSummaryPreview);

        mainContent.Controls.Add(cardColors, 0, 0);
        mainContent.Controls.Add(cardSizes, 0, 1);
        mainContent.Controls.Add(cardDefaults, 0, 2);
        mainContent.Controls.Add(cardPreview, 0, 3);

        scrollPnl.Controls.Add(mainContent);

        // 3. Footer Bar with Generate and Cancel buttons
        var pnlFooter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
        var btnPnl = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };

        _btnGenerate = new Button
        {
            Text = "⚡ Generate Variants",
            Width = 220,
            Height = 42,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(_btnGenerate);
        _btnGenerate.Click += (s, e) => GenerateMatrix();

        var btnCancel = new Button { Text = "Cancel", Width = 100, Height = 42, Margin = new Padding(0, 0, 10, 0) };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        btnPnl.Controls.Add(_btnGenerate);
        btnPnl.Controls.Add(btnCancel);
        pnlFooter.Controls.Add(btnPnl);

        rootTable.Controls.Add(pnlHeader, 0, 0);
        rootTable.Controls.Add(scrollPnl, 0, 1);
        rootTable.Controls.Add(pnlFooter, 0, 2);

        Controls.Add(rootTable);
        UpdatePreview();
    }

    private void ToggleColorPill(string colorName)
    {
        var existing = _txtColors.Text.Split(new[] { ',', '/', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).ToList();

        if (existing.Contains(colorName, StringComparer.OrdinalIgnoreCase))
        {
            existing.RemoveAll(x => string.Equals(x, colorName, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            existing.Add(colorName);
        }

        _txtColors.Text = string.Join(", ", existing);
    }

    private void AddPresetButton(FlowLayoutPanel parent, string text, string sizeValues)
    {
        var btn = new Button
        {
            Text = text,
            Height = 28,
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 6)
        };
        AppTheme.StyleSecondaryButton(btn);
        btn.Click += (s, e) =>
        {
            _txtSizes.Text = sizeValues;
        };
        parent.Controls.Add(btn);
    }

    private static Panel BuildSectionCard(string title)
    {
        var card = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(14, 10, 14, 12),
            Margin = new Padding(0, 0, 0, 12)
        };
        card.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lbl = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Top,
            Height = 24,
            Margin = new Padding(0, 0, 0, 6)
        };
        card.Controls.Add(lbl);
        return card;
    }

    private List<string> ParseColors()
    {
        return _txtColors.Text.Split(new[] { ',', '/', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrEmpty(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private List<string> ParseSizes()
    {
        return _txtSizes.Text.Split(new[] { ',', '/', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrEmpty(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void UpdatePreview()
    {
        var colors = ParseColors();
        var sizes = ParseSizes();

        int numColors = colors.Count;
        int numSizes = sizes.Count;

        if (numColors == 0 && numSizes == 0)
        {
            _lblSummaryPreview.ForeColor = AppTheme.AccentWarning;
            _lblSummaryPreview.Text = "Please enter or select at least one Color or Size above to see combination count.";
            _btnGenerate.Text = "⚡ Generate Variants";
            _btnGenerate.Enabled = false;
            return;
        }

        int totalCount = (numColors > 0 && numSizes > 0)
            ? (numColors * numSizes)
            : Math.Max(numColors, numSizes);

        _lblSummaryPreview.ForeColor = AppTheme.AccentSuccess;
        if (numColors > 0 && numSizes > 0)
        {
            _lblSummaryPreview.Text = $"✓ Ready to generate: {numColors} Colors × {numSizes} Sizes = {totalCount} Unique Variants";
        }
        else if (numColors > 0)
        {
            _lblSummaryPreview.Text = $"✓ Ready to generate: {numColors} Color Variants";
        }
        else
        {
            _lblSummaryPreview.Text = $"✓ Ready to generate: {numSizes} Size/Weight Variants";
        }

        _btnGenerate.Text = $"⚡ Generate {totalCount} Variants";
        _btnGenerate.Enabled = true;
    }

    private void GenerateMatrix()
    {
        var colors = ParseColors();
        var sizes = ParseSizes();

        if (colors.Count == 0 && sizes.Count == 0)
        {
            UIHelper.ShowWarning("Please specify at least one Color or Size.");
            return;
        }

        if (!decimal.TryParse(_txtPrice.Text.Trim(), out var price) || price <= 0)
        {
            UIHelper.ShowWarning("Please enter a valid selling price greater than 0.");
            _txtPrice.Focus();
            return;
        }

        decimal.TryParse(_txtCost.Text.Trim(), out var cost);
        int stock = (int)_numStock.Value;
        int minStock = (int)_numMinStock.Value;
        string prefix = _txtSkuPrefix.Text.Trim();

        var colorList = colors.Count > 0 ? colors : new List<string> { "" };
        var sizeList = sizes.Count > 0 ? sizes : new List<string> { "" };

        GeneratedVariants.Clear();

        foreach (var c in colorList)
        {
            foreach (var s in sizeList)
            {
                if (string.IsNullOrEmpty(c) && string.IsNullOrEmpty(s)) continue;

                decimal varCost = cost;
                decimal varPrice = price;

                // Adjust cost and price if numeric measurement unit (e.g. 2.5 Kg)
                var numVal = TryExtractNumber(s);
                if (numVal.HasValue && _unit != "Pcs" && numVal.Value > 0)
                {
                    if (cost > 0) varCost = Math.Round((decimal)numVal.Value * cost, 2);
                    if (price > 0) varPrice = Math.Round((decimal)numVal.Value * price, 2);
                }

                string sku = "";
                if (!string.IsNullOrEmpty(prefix))
                {
                    var cClean = string.IsNullOrEmpty(c) ? "" : c.Replace(" ", "");
                    var sClean = string.IsNullOrEmpty(s) ? "" : s.Replace(" ", "");
                    sku = $"{prefix}-{cClean}-{sClean}".Trim('-');
                }

                GeneratedVariants.Add(new GeneratedVariantModel(
                    Color: c,
                    Size: s,
                    PurchaseCost: varCost,
                    SellingPrice: varPrice,
                    Stock: stock,
                    MinStock: minStock,
                    Sku: sku
                ));
            }
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private static double? TryExtractNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var match = System.Text.RegularExpressions.Regex.Match(text.Trim(), @"^([0-9]+(\.[0-9]+)?)");
        if (match.Success && double.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
        {
            return val;
        }
        return null;
    }
}
