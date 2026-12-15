using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Inventory;

public sealed class InventoryMovementForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IInventoryService _inventoryService;
    private readonly IProductService _productService;
    private readonly StockMovementType _type;
    private readonly int? _initialProductId;

    private ComboBox _cmbProduct = null!;
    private Panel _pnlVariantGroup = null!;
    private ComboBox _cmbVariant = null!;
    private Label _lblStockInfo = null!;
    private NumericUpDown _numQuantity = null!;
    private TextBox _txtNotes = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    private List<ProductDto> _products = new();

    public InventoryMovementForm(IServiceProvider serviceProvider, StockMovementType type, int? initialProductId)
    {
        _serviceProvider = serviceProvider;
        _inventoryService = serviceProvider.GetRequiredService<IInventoryService>();
        _productService = serviceProvider.GetRequiredService<IProductService>();
        _type = type;
        _initialProductId = initialProductId;

        InitializeComponent();
        Load += async (s, e) => await LoadProductsAsync();
    }

    private void InitializeComponent()
    {
        var titleText = _type switch
        {
            StockMovementType.StockIn => "Stock In (Add Inventory)",
            StockMovementType.StockOut => "Stock Out (Remove Inventory)",
            StockMovementType.Adjustment => "Adjust Stock Balance",
            _ => "Inventory Movement"
        };

        Text = titleText;
        Size = new Size(600, 560);
        MinimumSize = new Size(540, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // 1. Header Panel (DPI-safe TableLayoutPanel)
        var pnlHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 14, 24, 12)
        };
        pnlHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlHeader.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
        };

        var lblHeader = new Label
        {
            Text = titleText,
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 3)
        };

        var lblSubtitle = new Label
        {
            Text = _type == StockMovementType.StockIn
                ? "Add incoming inventory units for products and color/size variants."
                : (_type == StockMovementType.StockOut
                    ? "Deduct damaged, lost, or written-off inventory units."
                    : "Update the physical stock count to match current shelf inventory."),
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            MaximumSize = new Size(520, 0),
            UseMnemonic = false,
            Margin = new Padding(0)
        };

        pnlHeader.Controls.Add(lblHeader, 0, 0);
        pnlHeader.Controls.Add(lblSubtitle, 0, 1);

        // 2. Bottom Actions Panel (Dock = Bottom, height = 66)
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 66,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 13, 24, 13)
        };
        pnlBottom.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, pnlBottom.Width, 0);
        };

        var flowButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0)
        };

        _btnSave = new Button
        {
            Text = "💾 Apply Movement",
            AutoSize = true,
            MinimumSize = new Size(165, 40),
            Height = 40,
            Padding = new Padding(14, 0, 14, 0),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseMnemonic = false
        };
        if (_type == StockMovementType.StockOut)
            AppTheme.StyleDangerButton(_btnSave);
        else if (_type == StockMovementType.StockIn)
            AppTheme.StyleCustomColorButton(_btnSave, AppTheme.AccentSuccess);
        else
            AppTheme.StylePrimaryButton(_btnSave);

        _btnSave.Click += async (s, e) => await SaveAsync();

        _btnCancel = new Button
        {
            Text = "Cancel",
            AutoSize = true,
            MinimumSize = new Size(100, 40),
            Height = 40,
            Padding = new Padding(12, 0, 12, 0),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        flowButtons.Controls.Add(_btnSave);
        flowButtons.Controls.Add(_btnCancel);
        pnlBottom.Controls.Add(flowButtons);

        // 3. Central Content Panel (Dock = Fill, responsive TableLayoutPanel)
        var pnlContent = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(24, 18, 24, 18),
            AutoScroll = true
        };

        var formTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 4,
            Margin = new Padding(0)
        };
        formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        formTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Group 1: Product Selection
        var pnlProd = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 14)
        };
        pnlProd.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        var lblProd = new Label { Text = "Product *", AutoSize = true, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, Margin = new Padding(0, 0, 0, 6) };
        _cmbProduct = new ComboBox
        {
            Dock = DockStyle.Top,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Margin = new Padding(0)
        };
        _cmbProduct.SelectedIndexChanged += (s, e) => OnProductSelectionChanged();
        pnlProd.Controls.Add(lblProd, 0, 0);
        pnlProd.Controls.Add(_cmbProduct, 0, 1);

        // Group 2: Color & Size Variant Selection (Auto-collapses cleanly when hidden)
        _pnlVariantGroup = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 14),
            Visible = false
        };
        ((TableLayoutPanel)_pnlVariantGroup).ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var lblVar = new Label { Text = "Color & Size Variant *", AutoSize = true, ForeColor = AppTheme.AccentPrimary, Font = AppTheme.FontBodyBold, Margin = new Padding(0, 0, 0, 6), UseMnemonic = false };
        _cmbVariant = new ComboBox
        {
            Dock = DockStyle.Top,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Margin = new Padding(0, 0, 0, 4)
        };
        _cmbVariant.SelectedIndexChanged += (s, e) => OnVariantSelectionChanged();

        _lblStockInfo = new Label
        {
            Text = "Current Variant Stock: —",
            AutoSize = true,
            ForeColor = AppTheme.TextSecondary,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
            Margin = new Padding(2, 0, 0, 0)
        };

        ((TableLayoutPanel)_pnlVariantGroup).Controls.Add(lblVar, 0, 0);
        ((TableLayoutPanel)_pnlVariantGroup).Controls.Add(_cmbVariant, 0, 1);
        ((TableLayoutPanel)_pnlVariantGroup).Controls.Add(_lblStockInfo, 0, 2);

        // Group 3: Quantity Input
        var pnlQty = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 14)
        };
        pnlQty.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        string qtyLabel = _type == StockMovementType.Adjustment ? "New Stock Level *" : (_type == StockMovementType.StockIn ? "Add Quantity (Stock In) *" : "Remove Quantity (Stock Out) *");
        var lblQty = new Label { Text = qtyLabel, AutoSize = true, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, Margin = new Padding(0, 0, 0, 6) };
        _numQuantity = new NumericUpDown
        {
            Dock = DockStyle.Top,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Minimum = 0,
            Maximum = 1000000,
            Value = 1,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0)
        };
        pnlQty.Controls.Add(lblQty, 0, 0);
        pnlQty.Controls.Add(_numQuantity, 0, 1);

        // Group 4: Reason / Notes
        var pnlNotesGroup = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        pnlNotesGroup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        var lblNotes = new Label { Text = "Reason / Notes", AutoSize = true, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, Margin = new Padding(0, 0, 0, 6) };
        _txtNotes = new TextBox { Multiline = true, Height = 68, Font = AppTheme.FontBody };
        var pnlNotes = AppTheme.WrapInputPanel(_txtNotes);
        pnlNotes.Dock = DockStyle.Top;
        pnlNotes.Height = 76;
        pnlNotesGroup.Controls.Add(lblNotes, 0, 0);
        pnlNotesGroup.Controls.Add(pnlNotes, 0, 1);

        formTable.Controls.Add(pnlProd, 0, 0);
        formTable.Controls.Add(_pnlVariantGroup, 0, 1);
        formTable.Controls.Add(pnlQty, 0, 2);
        formTable.Controls.Add(pnlNotesGroup, 0, 3);
        pnlContent.Controls.Add(formTable);

        // Add controls in docked layout order
        Controls.Add(pnlContent);
        Controls.Add(pnlBottom);
        Controls.Add(pnlHeader);
    }

    private async Task LoadProductsAsync()
    {
        var raw = await _productService.GetAllAsync();
        _products = raw.ToList();

        _cmbProduct.DisplayMember = "Name";
        _cmbProduct.ValueMember = "Id";
        _cmbProduct.DataSource = _products;

        if (_initialProductId.HasValue)
        {
            _cmbProduct.SelectedValue = _initialProductId.Value;
        }
        else if (_products.Count > 0)
        {
            _cmbProduct.SelectedIndex = 0;
        }

        OnProductSelectionChanged();
    }

    private class VariantComboItem
    {
        public int Id { get; set; }
        public string DisplayText { get; set; } = string.Empty;
        public int Stock { get; set; }
        public override string ToString() => DisplayText;
    }

    private void OnProductSelectionChanged()
    {
        if (_cmbProduct.SelectedItem is not ProductDto selectedProduct)
        {
            _pnlVariantGroup.Visible = false;
            _lblStockInfo.Text = "Current Stock: —";
            return;
        }

        var activeVariants = selectedProduct.Variants?.Where(v => v.IsActive).ToList() ?? new();
        if (activeVariants.Count > 0)
        {
            _pnlVariantGroup.Visible = true;

            var items = new List<VariantComboItem>();
            foreach (var v in activeVariants)
            {
                var colorStr = string.IsNullOrWhiteSpace(v.Color) ? "" : v.Color;
                var sizeStr = string.IsNullOrWhiteSpace(v.Size) ? "" : v.Size;
                var variantLabel = string.Join(" - ", new[] { colorStr, sizeStr }.Where(s => !string.IsNullOrEmpty(s)));
                if (string.IsNullOrEmpty(variantLabel)) variantLabel = "Standard";

                items.Add(new VariantComboItem
                {
                    Id = v.Id,
                    DisplayText = $"{variantLabel} (Current Stock: {v.CurrentStock} units)",
                    Stock = v.CurrentStock
                });
            }

            _cmbVariant.DataSource = items;
            _cmbVariant.DisplayMember = nameof(VariantComboItem.DisplayText);
            _cmbVariant.ValueMember = nameof(VariantComboItem.Id);

            if (items.Count > 0)
            {
                _cmbVariant.SelectedIndex = 0;
            }
            OnVariantSelectionChanged();
        }
        else
        {
            _pnlVariantGroup.Visible = false;
            _lblStockInfo.Text = $"Current Product Stock: {selectedProduct.CurrentStock} units";
            if (_type == StockMovementType.Adjustment)
            {
                _numQuantity.Value = Math.Max(0, selectedProduct.CurrentStock);
            }
        }
    }

    private void OnVariantSelectionChanged()
    {
        if (_cmbVariant.SelectedItem is VariantComboItem selectedVariant)
        {
            _lblStockInfo.Text = $"Current Variant Stock: {selectedVariant.Stock} units";
            if (_type == StockMovementType.Adjustment)
            {
                _numQuantity.Value = Math.Max(0, selectedVariant.Stock);
            }
        }
    }

    private async Task SaveAsync()
    {
        if (_cmbProduct.SelectedValue == null)
        {
            UIHelper.ShowWarning("Please select a product.");
            return;
        }

        int productId = (int)_cmbProduct.SelectedValue;
        var selectedProduct = _products.FirstOrDefault(p => p.Id == productId);
        var activeVariants = selectedProduct?.Variants?.Where(v => v.IsActive).ToList() ?? new();

        int? variantId = null;
        if (activeVariants.Count > 0)
        {
            if (_cmbVariant.SelectedItem is VariantComboItem varItem)
            {
                variantId = varItem.Id;
            }
            else
            {
                UIHelper.ShowWarning("Please select the specific Color/Size variant to update.");
                return;
            }
        }

        int qty = (int)_numQuantity.Value;
        string notes = _txtNotes.Text.Trim();
        int userId = SessionManager.CurrentUserId ?? 1;

        try
        {
            if (_type == StockMovementType.StockIn)
                await _inventoryService.StockInAsync(productId, qty, notes, userId, variantId);
            else if (_type == StockMovementType.StockOut)
                await _inventoryService.StockOutAsync(productId, qty, notes, userId, variantId);
            else if (_type == StockMovementType.Adjustment)
                await _inventoryService.AdjustStockAsync(productId, qty, notes, userId, variantId);

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error applying inventory movement: {ex.Message}");
        }
    }
}
