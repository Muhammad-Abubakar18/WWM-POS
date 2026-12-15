using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplyVariantBreakdownDialog : Form
{
    private readonly int _productId;
    private readonly string _productName;
    private readonly decimal _unitPrice;
    private readonly int? _categoryId;
    private readonly int? _brandId;
    private readonly List<ProductVariantDto> _availableVariants;
    private readonly List<SupplyShipmentItemDto> _currentItems;

    private DataGridView _grid = null!;
    private Label _lblSummary = null!;
    private TextBox _txtQuickSizes = null!;
    private TextBox _txtQuickColors = null!;
    private NumericUpDown _numDefaultQty = null!;
    private Button _btnGenerate = null!;
    private Button _btnAddRow = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public List<SupplyShipmentItemDto> ResultItems { get; private set; } = new();
    public int TotalQuantity => ResultItems.Sum(x => x.Quantity);

    public SupplyVariantBreakdownDialog(
        int productId,
        string productName,
        decimal unitPrice,
        List<ProductVariantDto> availableVariants,
        List<SupplyShipmentItemDto>? existingItems = null,
        int? categoryId = null,
        int? brandId = null)
    {
        _productId = productId;
        _productName = string.IsNullOrWhiteSpace(productName) ? "Product" : productName;
        _unitPrice = unitPrice > 0 ? unitPrice : 0;
        _categoryId = categoryId;
        _brandId = brandId;
        _availableVariants = availableVariants ?? new List<ProductVariantDto>();
        _currentItems = existingItems != null ? new List<SupplyShipmentItemDto>(existingItems) : new List<SupplyShipmentItemDto>();

        InitializeComponent();
        PopulateInitialGrid();
    }

    private void InitializeComponent()
    {
        Text = $"Size & Color Variant Distribution — {_productName}";
        Size = new Size(820, 620);
        MinimumSize = new Size(720, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // ── 1. Header ──────────────────────────────────────────────────────────
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 10, 20, 10)
        };

        var lblTitle = new Label
        {
            Text = $"🎨 Size & Color Variant Matrix — {_productName}",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(20, 10)
        };
        var lblSubtitle = new Label
        {
            Text = "Add multiple sizes (S, M, L, 40, 42...) and colors (Red, Blue...) with dedicated quantities & unit costs.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(22, 40)
        };
        header.Controls.AddRange(new Control[] { lblTitle, lblSubtitle });

        // ── 2. Footer ──────────────────────────────────────────────────────────
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };

        _lblSummary = new Label
        {
            Text = "Total: 0 Units | Rs. 0.00",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            AutoSize = true,
            Location = new Point(20, 18)
        };

        _btnSave = new Button
        {
            Text = "💾 Apply Variant Distribution",
            Size = new Size(230, 40),
            BackColor = AppTheme.AccentSuccess,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Location = new Point(footer.Width - 360, 12),
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Cursor = Cursors.Hand
        };
        _btnSave.FlatAppearance.BorderSize = 0;
        _btnSave.Click += BtnSave_Click;

        _btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(100, 40),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextSecondary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Location = new Point(footer.Width - 120, 12),
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Cursor = Cursors.Hand
        };
        _btnCancel.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        footer.Controls.AddRange(new Control[] { _lblSummary, _btnSave, _btnCancel });

        // ── 3. Quick Combination Generator Card (Top of Main) ─────────────────
        var pnlQuickGen = new Panel
        {
            Dock = DockStyle.Top,
            Height = 78,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 10)
        };
        pnlQuickGen.Paint += (s, e) =>
        {
            using var p = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(p, 0, 0, pnlQuickGen.Width - 1, pnlQuickGen.Height - 1);
        };

        var lblQuickT = new Label
        {
            Text = "⚡ Quick Matrix Generator (Comma separated sizes & colors):",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(12, 6),
            AutoSize = true
        };

        var lblSizes = new Label { Text = "Sizes:", Location = new Point(12, 28), AutoSize = true, ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _txtQuickSizes = new TextBox
        {
            Location = new Point(12, 46),
            Size = new Size(180, 26),
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "e.g. S, M, L, XL or 40,42"
        };

        var lblColors = new Label { Text = "Colors:", Location = new Point(200, 28), AutoSize = true, ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _txtQuickColors = new TextBox
        {
            Location = new Point(200, 46),
            Size = new Size(180, 26),
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "e.g. Red, Blue, Black"
        };

        var lblQty = new Label { Text = "Qty/Var:", Location = new Point(388, 28), AutoSize = true, ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _numDefaultQty = new NumericUpDown
        {
            Location = new Point(388, 46),
            Size = new Size(70, 26),
            Minimum = 1,
            Maximum = 99999,
            Value = 1,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary
        };

        _btnGenerate = new Button
        {
            Text = "⚡ Generate Combinations",
            Location = new Point(468, 44),
            Size = new Size(180, 28),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontSmall,
            Cursor = Cursors.Hand
        };
        _btnGenerate.FlatAppearance.BorderSize = 0;
        _btnGenerate.Click += BtnGenerate_Click;

        _btnAddRow = new Button
        {
            Text = "＋ Add Row",
            Location = new Point(656, 44),
            Size = new Size(110, 28),
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontSmall,
            Cursor = Cursors.Hand
        };
        _btnAddRow.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        _btnAddRow.Click += (s, e) => AddBlankVariantRow();

        pnlQuickGen.Controls.AddRange(new Control[]
        {
            lblQuickT, lblSizes, _txtQuickSizes, lblColors, _txtQuickColors, lblQty, _numDefaultQty, _btnGenerate, _btnAddRow
        });

        // ── 4. Main Variants Grid ──────────────────────────────────────────────
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundDark,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 36 }
        };

        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Padding = new Padding(8, 6, 8, 6),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };

        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody,
            SelectionBackColor = AppTheme.AccentHover,
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 2, 6, 2)
        };

        var colVarId = new DataGridViewTextBoxColumn { Name = "VariantId", HeaderText = "ID", Visible = false };
        var colSize = new DataGridViewTextBoxColumn { Name = "Size", HeaderText = "Size *", FillWeight = 18 };
        var colColor = new DataGridViewTextBoxColumn { Name = "Color", HeaderText = "Color *", FillWeight = 18 };
        var colSku = new DataGridViewTextBoxColumn { Name = "SKU", HeaderText = "SKU / Code", FillWeight = 18 };
        var colQty = new DataGridViewTextBoxColumn { Name = "Quantity", HeaderText = "Quantity *", FillWeight = 14 };
        var colPrice = new DataGridViewTextBoxColumn { Name = "UnitPrice", HeaderText = "Unit Cost (Rs.)", FillWeight = 16 };
        var colSellingPrice = new DataGridViewTextBoxColumn { Name = "SellingPrice", HeaderText = "Selling Price (Rs.)", FillWeight = 16 };
        var colTotal = new DataGridViewTextBoxColumn { Name = "LineTotal", HeaderText = "Total (Rs.)", FillWeight = 16, ReadOnly = true };
        var colDelete = new DataGridViewButtonColumn { Name = "BtnDelete", HeaderText = "Action", Text = "🗑 Del", UseColumnTextForButtonValue = true, FillWeight = 10, FlatStyle = FlatStyle.Flat };

        _grid.Columns.AddRange(new DataGridViewColumn[]
        {
            colVarId, colSize, colColor, colSku, colQty, colPrice, colSellingPrice, colTotal, colDelete
        });

        _grid.CellValueChanged += (s, e) => Grid_CellValueChanged(e);
        _grid.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (_grid.IsCurrentCellDirty)
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _grid.CellContentClick += Grid_CellContentClick;

        var container = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 12, 16, 12),
            BackColor = AppTheme.BackgroundDark
        };
        container.Controls.Add(_grid);
        container.Controls.Add(pnlQuickGen);

        Controls.Add(container);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private void PopulateInitialGrid()
    {
        _grid.Rows.Clear();

        if (_currentItems.Count > 0)
        {
            foreach (var item in _currentItems)
            {
                int rIdx = _grid.Rows.Add();
                var row = _grid.Rows[rIdx];
                row.Cells["VariantId"].Value = item.ProductVariantId ?? 0;
                row.Cells["Size"].Value = item.SelectedSize ?? "";
                row.Cells["Color"].Value = item.SelectedColor ?? "";
                row.Cells["SKU"].Value = $"{_productName}-{item.SelectedSize}-{item.SelectedColor}".Replace(" ", "");
                row.Cells["Quantity"].Value = item.Quantity > 0 ? item.Quantity.ToString() : "1";
                row.Cells["UnitPrice"].Value = item.UnitPrice > 0 ? item.UnitPrice.ToString("N2") : _unitPrice.ToString("N2");
                decimal sellP = item.SellingPrice > 0 ? item.SellingPrice : (item.UnitPrice > 0 ? Math.Round(item.UnitPrice * 1.25m, 2) : Math.Round(_unitPrice * 1.25m, 2));
                row.Cells["SellingPrice"].Value = sellP.ToString("N2");
                decimal p = item.UnitPrice > 0 ? item.UnitPrice : _unitPrice;
                row.Cells["LineTotal"].Value = (item.Quantity * p).ToString("N2");
            }
        }
        else if (_availableVariants.Count > 0)
        {
            foreach (var v in _availableVariants)
            {
                int rIdx = _grid.Rows.Add();
                var row = _grid.Rows[rIdx];
                row.Cells["VariantId"].Value = v.Id;
                row.Cells["Size"].Value = v.Size ?? "";
                row.Cells["Color"].Value = v.Color ?? "";
                row.Cells["SKU"].Value = v.Sku ?? $"{_productName}-{v.Size}-{v.Color}".Replace(" ", "");
                row.Cells["Quantity"].Value = "1";
                decimal p = v.PurchasePrice ?? _unitPrice;
                row.Cells["UnitPrice"].Value = p.ToString("N2");
                row.Cells["SellingPrice"].Value = (p > 0 ? Math.Round(p * 1.25m, 2) : 0).ToString("N2");
                row.Cells["LineTotal"].Value = p.ToString("N2");
            }
        }
        else
        {
            // Add initial default template rows
            AddBlankVariantRow(size: "M", color: "Standard", qty: 1);
            AddBlankVariantRow(size: "L", color: "Standard", qty: 1);
        }

        UpdateTotalPreview();
    }

    private void AddBlankVariantRow(string size = "", string color = "", int qty = 1)
    {
        int rIdx = _grid.Rows.Add();
        var row = _grid.Rows[rIdx];
        row.Cells["VariantId"].Value = 0;
        row.Cells["Size"].Value = size;
        row.Cells["Color"].Value = color;
        row.Cells["SKU"].Value = $"{_productName}-{size}-{color}".Replace(" ", "");
        row.Cells["Quantity"].Value = qty.ToString();
        row.Cells["UnitPrice"].Value = _unitPrice.ToString("N2");
        row.Cells["SellingPrice"].Value = (_unitPrice > 0 ? Math.Round(_unitPrice * 1.25m, 2) : 0).ToString("N2");
        row.Cells["LineTotal"].Value = (qty * _unitPrice).ToString("N2");
        UpdateTotalPreview();
    }

    private void BtnGenerate_Click(object? sender, EventArgs e)
    {
        string rawSizes = _txtQuickSizes.Text.Trim();
        string rawColors = _txtQuickColors.Text.Trim();
        int defQty = (int)_numDefaultQty.Value;

        var sizeList = rawSizes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var colorList = rawColors.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        if (sizeList.Count == 0 && colorList.Count == 0)
        {
            UIHelper.ShowWarning("Please enter at least one size or color (e.g. 'S, M, L' and 'Red, Blue').");
            return;
        }

        if (sizeList.Count == 0) sizeList.Add("Standard");
        if (colorList.Count == 0) colorList.Add("Standard");

        foreach (var s in sizeList)
        {
            foreach (var c in colorList)
            {
                // Check if already in grid
                bool exists = false;
                foreach (DataGridViewRow existingRow in _grid.Rows)
                {
                    if (string.Equals(existingRow.Cells["Size"].Value?.ToString(), s, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(existingRow.Cells["Color"].Value?.ToString(), c, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    int rIdx = _grid.Rows.Add();
                    var row = _grid.Rows[rIdx];
                    row.Cells["VariantId"].Value = 0;
                    row.Cells["Size"].Value = s;
                    row.Cells["Color"].Value = c;
                    row.Cells["SKU"].Value = $"{_productName}-{s}-{c}".Replace(" ", "");
                    row.Cells["Quantity"].Value = defQty.ToString();
                    row.Cells["UnitPrice"].Value = _unitPrice.ToString("N2");
                    row.Cells["SellingPrice"].Value = (_unitPrice > 0 ? Math.Round(_unitPrice * 1.25m, 2) : 0).ToString("N2");
                    row.Cells["LineTotal"].Value = (defQty * _unitPrice).ToString("N2");
                }
            }
        }

        UpdateTotalPreview();
        UIHelper.ShowSuccess("Variants generated and added to distribution list!");
    }

    private void Grid_CellValueChanged(DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
        var row = _grid.Rows[e.RowIndex];

        if (e.ColumnIndex == _grid.Columns["Quantity"].Index || e.ColumnIndex == _grid.Columns["UnitPrice"].Index)
        {
            int.TryParse(row.Cells["Quantity"].Value?.ToString(), out int q);
            decimal.TryParse(row.Cells["UnitPrice"].Value?.ToString(), out decimal p);
            row.Cells["LineTotal"].Value = (q * p).ToString("N2");
        }

        if (e.ColumnIndex == _grid.Columns["Size"].Index || e.ColumnIndex == _grid.Columns["Color"].Index)
        {
            string s = row.Cells["Size"].Value?.ToString() ?? "";
            string c = row.Cells["Color"].Value?.ToString() ?? "";
            row.Cells["SKU"].Value = $"{_productName}-{s}-{c}".Replace(" ", "");
        }

        UpdateTotalPreview();
    }

    private void Grid_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["BtnDelete"].Index)
        {
            _grid.Rows.RemoveAt(e.RowIndex);
            UpdateTotalPreview();
        }
    }

    private void UpdateTotalPreview()
    {
        int totalQty = 0;
        decimal totalAmt = 0;

        foreach (DataGridViewRow row in _grid.Rows)
        {
            int.TryParse(row.Cells["Quantity"].Value?.ToString(), out int q);
            decimal.TryParse(row.Cells["UnitPrice"].Value?.ToString(), out decimal p);
            if (q > 0)
            {
                totalQty += q;
                totalAmt += (q * p);
            }
        }

        _lblSummary.Text = $"Total: {totalQty} Units | Rs. {totalAmt:N2}";
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        ResultItems.Clear();

        foreach (DataGridViewRow row in _grid.Rows)
        {
            string size = row.Cells["Size"].Value?.ToString()?.Trim() ?? "";
            string color = row.Cells["Color"].Value?.ToString()?.Trim() ?? "";
            string qtyStr = row.Cells["Quantity"].Value?.ToString() ?? "0";
            string priceStr = row.Cells["UnitPrice"].Value?.ToString() ?? _unitPrice.ToString("0.##");
            string sellStr = row.Cells["SellingPrice"].Value?.ToString() ?? "0";

            int.TryParse(qtyStr, out int qty);
            decimal.TryParse(priceStr, out decimal price);
            decimal.TryParse(sellStr, out decimal sellingPrice);

            int? vId = null;
            if (row.Cells["VariantId"].Value != null && int.TryParse(row.Cells["VariantId"].Value.ToString(), out int parsedId) && parsedId > 0)
            {
                vId = parsedId;
            }

            if (qty > 0 && (!string.IsNullOrWhiteSpace(size) || !string.IsNullOrWhiteSpace(color)))
            {
                decimal effectiveSell = sellingPrice > 0 ? sellingPrice : (price > 0 ? Math.Round(price * 1.25m, 2) : 0);

                ResultItems.Add(new SupplyShipmentItemDto
                {
                    ProductId = _productId,
                    ProductName = _productName,
                    CategoryId = _categoryId,
                    BrandId = _brandId,
                    ProductVariantId = vId,
                    SelectedSize = size,
                    SelectedColor = color,
                    Quantity = qty,
                    UnitPrice = price,
                    SellingPrice = effectiveSell,
                    TotalPrice = qty * price
                });
            }
        }

        if (ResultItems.Count == 0)
        {
            UIHelper.ShowWarning("Please specify at least one valid variant with size/color and quantity greater than 0.");
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
