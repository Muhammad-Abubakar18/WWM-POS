using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public sealed class SelectedVariantItem
{
    public ProductVariantDto Variant { get; }
    public int Quantity { get; set; }
    public decimal CustomPrice { get; set; }
    public decimal BasePrice { get; }

    public SelectedVariantItem(ProductVariantDto variant, int quantity, decimal customPrice, decimal basePrice)
    {
        Variant = variant;
        Quantity = quantity;
        CustomPrice = customPrice;
        BasePrice = basePrice;
    }
}

public sealed class VariantSelectionDialog : Form
{
    private readonly ProductDto _product;
    public List<SelectedVariantItem> SelectedItems { get; } = new();

    // Backward-compatibility properties
    public ProductVariantDto? SelectedVariant => SelectedItems.FirstOrDefault()?.Variant;
    public int SelectedQuantity => SelectedItems.FirstOrDefault()?.Quantity ?? 1;

    private readonly bool _isEditingExisting;
    private DataGridView _gridVariants = null!;
    private Button _btnAddToCart = null!;
    private Label _lblStockStatus = null!;
    private Panel _pnlStatusBanner = null!;
    private readonly List<VariantRowModel> _rows = new();

    public VariantSelectionDialog(ProductDto product, IEnumerable<VariantBreakdownDto>? initialBreakdown = null)
    {
        _product = product;
        _isEditingExisting = initialBreakdown != null && initialBreakdown.Any();
        InitializeUI(initialBreakdown);
    }

    private sealed class VariantRowModel
    {
        public ProductVariantDto Variant { get; }
        public decimal BasePrice { get; }
        public decimal DefaultPrice { get; }
        public decimal? CustomPrice { get; set; }
        public int Quantity { get; set; }

        public decimal EffectiveUnitPrice => (CustomPrice.HasValue && CustomPrice.Value >= BasePrice)
            ? CustomPrice.Value
            : DefaultPrice;

        public decimal TotalPrice => EffectiveUnitPrice * Quantity;

        public VariantRowModel(ProductVariantDto variant, decimal basePrice, decimal defaultPrice)
        {
            Variant = variant;
            BasePrice = basePrice;
            DefaultPrice = defaultPrice;
            CustomPrice = null; // Blank by default — user enters price himself
            Quantity = 0;
        }
    }

    private void InitializeUI(IEnumerable<VariantBreakdownDto>? initialBreakdown = null)
    {
        Text = $"Select Variants — {_product.Name}";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(930, 580);
        MinimumSize = new Size(820, 480);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var mainPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(18, 14, 18, 14),
            Margin = new Padding(0)
        };
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));  // Header
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Grid of variants
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));  // Selected Variant Banner
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));  // Bottom Action Buttons

        // ── 1. Header Card ──
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(16, 8, 16, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlHeader.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlHeader.Width - 1, pnlHeader.Height - 1);
        };

        var lblProdName = new Label
        {
            Text = $"🎨 {_product.Name}",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(14, 6),
            AutoSize = true
        };

        var unitLabel = _product.Unit == "Kg" ? "Weight / Size" : (_product.Unit == "Ft" ? "Length / Size" : "Color & Size");
        var lblSub = new Label
        {
            Text = $"Total In Stock: {_product.CurrentStock} units  •  Choose one or multiple {unitLabel} variants, adjust prices & quantities below:",
            UseMnemonic = false,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(16, 34),
            AutoSize = true
        };

        pnlHeader.Controls.Add(lblProdName);
        pnlHeader.Controls.Add(lblSub);

        // ── 2. DataGridView for Variants ──
        _gridVariants = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundPanel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 40 },
            Font = new Font("Segoe UI", 9.5f),
            GridColor = AppTheme.BorderDefault
        };

        _gridVariants.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 6, 0)
        };

        _gridVariants.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            SelectionBackColor = Color.FromArgb(238, 242, 255),
            SelectionForeColor = AppTheme.TextPrimary,
            Padding = new Padding(6, 0, 6, 0)
        };

        string sizeHeader = _product.Unit == "Kg" ? "Weight" : (_product.Unit == "Ft" ? "Length" : (_product.Unit == "g" ? "Weight (g)" : (_product.Unit == "m" ? "Length (m)" : "Size")));

        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColColor", HeaderText = "Color", FillWeight = 60, MinimumWidth = 50, ReadOnly = true });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColSize", HeaderText = sizeHeader, FillWeight = 65, MinimumWidth = 55, ReadOnly = true });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColStock", HeaderText = "Available Stock", FillWeight = 115, MinimumWidth = 100, ReadOnly = true });

        // Editable Unit Price (No initial text - user enters himself)
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ColPrice",
            HeaderText = "Unit Price (PKR) ✎",
            FillWeight = 105,
            MinimumWidth = 95,
            ReadOnly = false,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, ForeColor = AppTheme.AccentPrimary, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        });

        // Minus button
        _gridVariants.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "ColMinus",
            HeaderText = "",
            Text = "➖",
            UseColumnTextForButtonValue = true,
            FillWeight = 36,
            MinimumWidth = 34,
            ReadOnly = true
        });

        // Editable Quantity
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ColQty",
            HeaderText = "Qty ✎",
            FillWeight = 60,
            MinimumWidth = 50,
            ReadOnly = false,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10f, FontStyle.Bold) }
        });

        // Plus button
        _gridVariants.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "ColPlus",
            HeaderText = "",
            Text = "➕",
            UseColumnTextForButtonValue = true,
            FillWeight = 36,
            MinimumWidth = 34,
            ReadOnly = true
        });

        // Total
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ColTotal",
            HeaderText = "Total (PKR)",
            FillWeight = 95,
            MinimumWidth = 85,
            ReadOnly = true,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        });

        var variants = _product.Variants?.Where(v => v.IsActive).ToList() ?? new();
        var breakdownList = initialBreakdown?.ToList();
        var breakdownMap = breakdownList?
            .GroupBy(b => b.ProductVariantId)
            .ToDictionary(g => g.Key, g => (Quantity: g.Sum(x => x.Quantity), UnitPrice: g.First().UnitPrice));

        foreach (var v in variants)
        {
            decimal defaultPrice = _product.SellingPrice + (v.AdditionalPrice ?? 0m);
            decimal minPurchasePrice = v.PurchasePrice is > 0 ? v.PurchasePrice.Value : _product.PurchasePrice;
            var model = new VariantRowModel(v, minPurchasePrice, defaultPrice);

            if (breakdownMap != null && breakdownMap.TryGetValue(v.Id, out var existing))
            {
                model.Quantity = existing.Quantity;
                if (existing.UnitPrice != defaultPrice && existing.UnitPrice >= minPurchasePrice)
                {
                    model.CustomPrice = existing.UnitPrice;
                }
            }

            _rows.Add(model);

            string stockText = v.CurrentStock > 0 ? $"{v.CurrentStock} units (✓ In Stock)" : "0 units (✖ Out of Stock)";

            int rowIdx = _gridVariants.Rows.Add(
                string.IsNullOrWhiteSpace(v.Color) ? "—" : v.Color,
                string.IsNullOrWhiteSpace(v.Size) ? "—" : v.Size,
                stockText,
                model.CustomPrice.HasValue ? model.CustomPrice.Value.ToString("0.##") : "",
                "➖",
                model.Quantity.ToString(),
                "➕",
                model.Quantity > 0 ? UIHelper.FormatCurrency(model.TotalPrice) : "—"
            );
            _gridVariants.Rows[rowIdx].Tag = model;

            if (v.CurrentStock <= 0 && model.Quantity == 0)
            {
                _gridVariants.Rows[rowIdx].DefaultCellStyle.ForeColor = Color.FromArgb(239, 68, 68);
            }
        }

        _gridVariants.CellContentClick += GridVariants_CellContentClick;
        _gridVariants.CellEndEdit += GridVariants_CellEndEdit;

        // ── 3. Selection Status Banner ──
        _pnlStatusBanner = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(240, 253, 244),
            Margin = new Padding(0, 4, 0, 4),
            Padding = new Padding(12, 6, 12, 6)
        };
        _pnlStatusBanner.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlStatusBanner.Width - 1, _pnlStatusBanner.Height - 1);
        };

        _lblStockStatus = new Label
        {
            Text = "Please select variants and enter quantities.",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _pnlStatusBanner.Controls.Add(_lblStockStatus);

        // ── 4. Bottom Row: Quick Toggles (Left) + Action Buttons (Right) ──
        var bottomLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
        bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));

        var pnlQuickActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 0)
        };

        var btnSelectAll = new Button
        {
            Text = "⚡ 1 of Each (In-Stock)",
            UseMnemonic = false,
            Width = 165,
            Height = 36,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnSelectAll);
        btnSelectAll.Click += (s, e) =>
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Variant.CurrentStock > 0)
                {
                    _rows[i].Quantity = 1;
                    UpdateRowDisplay(i);
                }
            }
            UpdateCalculations();
        };

        var btnClear = new Button
        {
            Text = "Reset",
            UseMnemonic = false,
            Width = 80,
            Height = 36,
            Font = new Font("Segoe UI", 9f),
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 0, 0, 0)
        };
        AppTheme.StyleSecondaryButton(btnClear);
        btnClear.Click += (s, e) =>
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Quantity = 0;
                _rows[i].CustomPrice = null;
                UpdateRowDisplay(i);
            }
            UpdateCalculations();
        };

        pnlQuickActions.Controls.Add(btnSelectAll);
        pnlQuickActions.Controls.Add(btnClear);

        var pnlButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 4, 0, 0)
        };

        _btnAddToCart = new Button
        {
            Text = "🛒 Add to Cart",
            UseMnemonic = false,
            Width = 220,
            Height = 38,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(_btnAddToCart);
        _btnAddToCart.Click += (s, e) => ConfirmSelection();

        var btnCancel = new Button
        {
            Text = "Cancel",
            UseMnemonic = false,
            Width = 95,
            Height = 38,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0)
        };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        pnlButtons.Controls.Add(_btnAddToCart);
        pnlButtons.Controls.Add(btnCancel);

        bottomLayout.Controls.Add(pnlQuickActions, 0, 0);
        bottomLayout.Controls.Add(pnlButtons, 1, 0);

        mainPanel.Controls.Add(pnlHeader, 0, 0);
        mainPanel.Controls.Add(_gridVariants, 0, 1);
        mainPanel.Controls.Add(_pnlStatusBanner, 0, 2);
        mainPanel.Controls.Add(bottomLayout, 0, 3);

        Controls.Add(mainPanel);
        UpdateCalculations();
    }

    private void GridVariants_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _rows.Count) return;

        var row = _rows[e.RowIndex];
        string colName = _gridVariants.Columns[e.ColumnIndex].Name;

        if (colName == "ColPlus")
        {
            if (row.Variant.CurrentStock <= 0)
            {
                UIHelper.ShowWarning("This variant is completely out of stock.");
                return;
            }

            if (row.Quantity < row.Variant.CurrentStock)
            {
                row.Quantity++;
                UpdateRowDisplay(e.RowIndex);
                UpdateCalculations();
            }
            else
            {
                UIHelper.ShowWarning($"Cannot add more than available stock ({row.Variant.CurrentStock} units).");
            }
        }
        else if (colName == "ColMinus")
        {
            if (row.Quantity > 0)
            {
                row.Quantity--;
                UpdateRowDisplay(e.RowIndex);
                UpdateCalculations();
            }
        }
    }

    private void GridVariants_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _rows.Count) return;

        var row = _rows[e.RowIndex];
        string colName = _gridVariants.Columns[e.ColumnIndex].Name;

        if (colName == "ColQty")
        {
            var cellVal = _gridVariants.Rows[e.RowIndex].Cells["ColQty"].Value?.ToString()?.Trim() ?? "";
            if (int.TryParse(cellVal, out int qty))
            {
                if (qty < 0) qty = 0;
                if (qty > row.Variant.CurrentStock)
                {
                    UIHelper.ShowWarning($"Quantity capped at available stock ({row.Variant.CurrentStock} units).");
                    qty = row.Variant.CurrentStock;
                }
                row.Quantity = qty;
            }
            else
            {
                row.Quantity = 0;
            }
            UpdateRowDisplay(e.RowIndex);
            UpdateCalculations();
        }
        else if (colName == "ColPrice")
        {
            var cellVal = _gridVariants.Rows[e.RowIndex].Cells["ColPrice"].Value?.ToString()?.Trim() ?? "";
            string cleaned = cellVal.Replace("PKR", "").Replace("₨", "").Replace(",", "").Trim();
            if (!string.IsNullOrEmpty(cleaned) && decimal.TryParse(cleaned, out decimal enteredPrice))
            {
                if (enteredPrice >= row.BasePrice)
                {
                    row.CustomPrice = enteredPrice;
                }
                else
                {
                    // Silently auto-replace with base price if entered price is lower than base price
                    row.CustomPrice = row.BasePrice;
                }
            }
            else
            {
                // Left blank - keep blank and use base price in calculation
                row.CustomPrice = null;
            }
            UpdateRowDisplay(e.RowIndex);
            UpdateCalculations();
        }
    }

    private void UpdateRowDisplay(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _rows.Count) return;
        var row = _rows[rowIndex];

        // Only display price if user explicitly entered it (or if it was snapped to base price)
        _gridVariants.Rows[rowIndex].Cells["ColPrice"].Value = row.CustomPrice.HasValue
            ? row.CustomPrice.Value.ToString("0.##")
            : "";

        _gridVariants.Rows[rowIndex].Cells["ColQty"].Value = row.Quantity.ToString();

        _gridVariants.Rows[rowIndex].Cells["ColTotal"].Value = row.Quantity > 0
            ? UIHelper.FormatCurrency(row.TotalPrice)
            : "—";
    }

    private void UpdateCalculations()
    {
        var selected = _rows.Where(r => r.Quantity > 0).ToList();
        int totalQty = selected.Sum(r => r.Quantity);
        decimal totalAmount = selected.Sum(r => r.TotalPrice);

        if (selected.Count == 0)
        {
            _lblStockStatus.Text = _isEditingExisting
                ? "No variants selected (Qty: 0). Click Save to remove from cart or ➕ to add."
                : "Please select variants by clicking ➕ or typing quantity.";
            _lblStockStatus.ForeColor = AppTheme.TextSecondary;
            _pnlStatusBanner.BackColor = AppTheme.BackgroundPanel;
            _btnAddToCart.Enabled = _isEditingExisting;
            _btnAddToCart.Text = _isEditingExisting ? "💾 Save (0 items / Remove)" : "🛒 Add to Cart";
        }
        else
        {
            var details = string.Join(", ", selected.Select(r =>
            {
                var label = !string.IsNullOrWhiteSpace(r.Variant.Size) ? r.Variant.Size : r.Variant.Color ?? "Variant";
                return $"{r.Quantity}x '{label}'";
            }));

            _lblStockStatus.Text = $"✔ {selected.Count} variant(s) selected ({details})  •  Total Qty: {totalQty}  •  Amount: {UIHelper.FormatCurrency(totalAmount)}";
            _lblStockStatus.ForeColor = AppTheme.AccentSuccess;
            _pnlStatusBanner.BackColor = Color.FromArgb(240, 253, 244);
            _btnAddToCart.Enabled = true;
            _btnAddToCart.Text = _isEditingExisting
                ? $"💾 Save Selection ({totalQty} item{(totalQty > 1 ? "s" : "")})"
                : $"🛒 Add to Cart ({totalQty} item{(totalQty > 1 ? "s" : "")})";
        }
    }

    private void ConfirmSelection()
    {
        var selected = _rows.Where(r => r.Quantity > 0).ToList();
        if (selected.Count == 0 && !_isEditingExisting)
        {
            UIHelper.ShowWarning("Please select at least one variant by increasing its quantity.");
            return;
        }

        SelectedItems.Clear();
        foreach (var item in selected)
        {
            if (item.Quantity > item.Variant.CurrentStock)
            {
                UIHelper.ShowWarning($"Quantity for '{(item.Variant.Color ?? "")} {(item.Variant.Size ?? "")}' ({item.Quantity}) exceeds available stock ({item.Variant.CurrentStock}).");
                return;
            }

            SelectedItems.Add(new SelectedVariantItem(
                item.Variant,
                item.Quantity,
                item.EffectiveUnitPrice,
                item.BasePrice
            ));
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
