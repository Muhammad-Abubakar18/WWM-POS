using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Exchange;

public sealed class ExchangeForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IExchangeService _exchangeService;
    private readonly IProductService _productService;
    private readonly ICategoryService _categoryService;
    private readonly ISaleService _saleService;
    private readonly string? _prefillInvoice;
    private readonly bool _defaultToReturn;

    // Search & Header
    private TextBox _txtInvoice = null!;
    private Button _btnSearchInvoice = null!;
    private Panel _pnlInvoiceBadge = null!;
    private Label _lblInvoiceSummary = null!;

    // Scope Switcher (Checkbox: Return Full Invoice)
    private CheckBox _chkReturnAll = null!;

    // Grid
    private DataGridView _gridSaleItems = null!;

    // Mode Selector (Return vs Exchange)
    private RadioButton _rbReturnRefund = null!;
    private RadioButton _rbExchangeSwap = null!;

    // Details & Banner
    private Label _lblOriginalProduct = null!;
    private Label _lblReturnQtyTitle = null!;
    private NumericUpDown _numReturnQty = null!;
    private Panel _pnlSelectedBanner = null!;

    // Exchange Filters (Category Dropdown + Search Box)
    private TableLayoutPanel _pnlFiltersRow = null!;
    private Label _lblCategoryFilter = null!;
    private ComboBox _cmbCategory = null!;
    private Label _lblSearchProd = null!;
    private TextBox _txtSearchProduct = null!;

    // Inputs Row (Replacement Prod, Unit Price, Qty, Add button)
    private TableLayoutPanel _inputsTable = null!;
    private Label _lblNewProductTitle = null!;
    private ComboBox _cmbNewProduct = null!;
    private Label _lblUnitPriceTitle = null!;
    private TextBox _txtUnitPrice = null!;
    private Label _lblQtyTitle = null!;
    private NumericUpDown _numQty = null!;
    private Button _btnAddReplacement = null!;
    private Panel _pnlReturnInfoCard = null!;
    private Label _lblReturnInfoText = null!;

    // Multi-Item Replacement Basket
    private Panel _pnlReplacementsContainer = null!;
    private DataGridView _gridReplacements = null!;
    private readonly List<ReplacementBasketItem> _replacementBasket = new();

    // Calculation & Summaries
    private Panel _pnlSummaryCard = null!;
    private Label _lblFinancialSummary = null!;
    private Label _lblInventorySummary = null!;

    // Notes & Actions
    private TextBox _txtNotes = null!;
    private Button _btnProcess = null!;
    private Button _btnCancel = null!;

    // State
    private List<ProductDto> _allProducts = new();
    private List<CategoryDto> _allCategories = new();
    private SaleItemDto? _selectedItem;
    private SaleDto? _currentSale;
    private bool _isLoading = false;
    private bool _isFiltering = false;

    public ExchangeForm(IServiceProvider serviceProvider, string? prefillInvoice = null, bool defaultToReturn = true)
    {
        _serviceProvider = serviceProvider;
        _prefillInvoice = prefillInvoice;
        _defaultToReturn = defaultToReturn;

        _exchangeService = serviceProvider.GetRequiredService<IExchangeService>();
        _productService  = serviceProvider.GetRequiredService<IProductService>();
        _categoryService = serviceProvider.GetRequiredService<ICategoryService>();
        _saleService     = serviceProvider.GetRequiredService<ISaleService>();

        InitializeComponent();

        this.Load += async (s, e) =>
        {
            await LoadDataAsync();
            if (!string.IsNullOrWhiteSpace(_prefillInvoice))
            {
                _txtInvoice.Text = _prefillInvoice;
                await SearchInvoiceAsync();
            }
        };
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Return & Product Exchange Terminal";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1220, 930);
        MinimumSize = new Size(1050, 780);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16, 12, 16, 14),
            Margin = new Padding(0)
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 138F)); // Row 0: Header & Search Card
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 168F)); // Row 1: Purchased Items Grid Card
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // Row 2: Action Studio Workflow Card

        // ═════════════════════════════════════════════════════════════
        // ── 1. Top Header & Search Combined Card ─────────────────────
        // ═════════════════════════════════════════════════════════════
        var pnlHeaderCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(16, 10, 16, 10),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlHeaderCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlHeaderCard.Width - 1, pnlHeaderCard.Height - 1);
        };

        var headerTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        headerTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F)); // Title
        headerTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F)); // Search Bar & Actions
        headerTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Invoice Details Badge

        // Header Title
        var lblTitle = new Label
        {
            Text = "🔄 Return & Product Exchange Terminal",
            UseMnemonic = false,
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0)
        };

        // Search Bar Controls
        var pnlSearchBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        pnlSearchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350F)); // Search Textbox
        pnlSearchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F)); // Lookup Button
        pnlSearchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));  // Return All Checkbox

        _txtInvoice = new TextBox
        {
            Font = AppTheme.FontInput,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            PlaceholderText = "Enter Invoice # (e.g. INV-20260907-001)...",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 10, 3)
        };
        _txtInvoice.KeyDown += async (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SearchInvoiceAsync();
            }
        };

        _btnSearchInvoice = new Button
        {
            Text = "🔍 Lookup Invoice",
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            Height = 34,
            Font = AppTheme.FontButton,
            Margin = new Padding(0, 2, 15, 2)
        };
        AppTheme.StylePrimaryButton(_btnSearchInvoice);
        _btnSearchInvoice.Click += async (s, e) => await SearchInvoiceAsync();

        _chkReturnAll = new CheckBox
        {
            Text = "⚡ Return Full Invoice (All items at once)",
            UseMnemonic = false,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentWarning,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false,
            Margin = new Padding(0),
            Cursor = Cursors.Hand
        };
        _chkReturnAll.CheckedChanged += (s, e) => OnScopeChanged();

        pnlSearchBar.Controls.Add(_txtInvoice, 0, 0);
        pnlSearchBar.Controls.Add(_btnSearchInvoice, 1, 0);
        pnlSearchBar.Controls.Add(_chkReturnAll, 2, 0);

        // Invoice Badge
        _pnlInvoiceBadge = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(12, 0, 12, 0),
            Margin = new Padding(0, 4, 0, 0)
        };
        _pnlInvoiceBadge.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlInvoiceBadge.Width - 1, _pnlInvoiceBadge.Height - 1);
        };

        _lblInvoiceSummary = new Label
        {
            Text = "ℹ️ Enter an invoice number above to load purchased items for return or multi-item swap.",
            UseMnemonic = false,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };
        _pnlInvoiceBadge.Controls.Add(_lblInvoiceSummary);

        headerTable.Controls.Add(lblTitle, 0, 0);
        headerTable.Controls.Add(pnlSearchBar, 0, 1);
        headerTable.Controls.Add(_pnlInvoiceBadge, 0, 2);
        pnlHeaderCard.Controls.Add(headerTable);

        // ═════════════════════════════════════════════════════════════
        // ── 2. Purchased Items Grid Card ────────────────────────────
        // ═════════════════════════════════════════════════════════════
        var gridContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(16, 8, 16, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        gridContainer.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, gridContainer.Width - 1, gridContainer.Height - 1);
        };

        var gridHeaderTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        gridHeaderTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        gridHeaderTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var pnlGridTopBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        pnlGridTopBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        pnlGridTopBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));

        var lblGridTitle = new Label
        {
            Text = "📋 Purchased Items from Invoice (Click an item to Return or Swap):",
            UseMnemonic = false,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var lblGridHelp = new Label
        {
            Text = "💡 Click an item row to select it for return/exchange",
            UseMnemonic = false,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };

        pnlGridTopBar.Controls.Add(lblGridTitle, 0, 0);
        pnlGridTopBar.Controls.Add(lblGridHelp, 1, 0);

        _gridSaleItems = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 32 },
            ColumnHeadersHeight = 30,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Padding = new Padding(6, 0, 6, 0)
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            }
        };

        _gridSaleItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductId", HeaderText = "ID", FillWeight = 40, MinimumWidth = 35, Visible = false });
        _gridSaleItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Purchased Product / Variant", FillWeight = 240, MinimumWidth = 160 });
        _gridSaleItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Quantity", HeaderText = "Qty Sold", FillWeight = 65, MinimumWidth = 55, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _gridSaleItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "UnitPrice", HeaderText = "Paid Unit Price", FillWeight = 110, MinimumWidth = 90, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridSaleItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalPrice", HeaderText = "Total Paid (PKR)", FillWeight = 115, MinimumWidth = 95, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridSaleItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Warranty", HeaderText = "Warranty Status", FillWeight = 115, MinimumWidth = 90 });

        _gridSaleItems.SelectionChanged += GridSaleItems_SelectionChanged;

        gridHeaderTable.Controls.Add(pnlGridTopBar, 0, 0);
        gridHeaderTable.Controls.Add(_gridSaleItems, 0, 1);
        gridContainer.Controls.Add(gridHeaderTable);

        // ═════════════════════════════════════════════════════════════
        // ── 3. Action Studio Workflow Card ──────────────────────────
        // ═════════════════════════════════════════════════════════════
        var actionCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(16, 8, 16, 8),
            Margin = new Padding(0),
            AutoScroll = true
        };
        actionCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, actionCard.Width - 1, actionCard.Height - 1);
        };

        var studioLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 8,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 0: Mode Selection
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 1: Selected Item Banner + Return Qty
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 2: Exchange Filters (Category + Search Product)
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 3: Add Replacement Item Row (Product, Qty, Add button)
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 4: Multi-Item Replacement Basket Grid
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 5: Financial Summary Box
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 6: Reason & Notes
        studioLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Row 7: Action Buttons Footer

        // ── Studio Row 0: Mode Selector ──
        var pnlMode = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 0, 0, 6),
            Padding = new Padding(0)
        };

        _rbReturnRefund = new RadioButton
        {
            Text = "💰 Return & Cash Refund (Money Back to Customer)",
            UseMnemonic = false,
            Font = new Font("Segoe UI Variable", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            AutoSize = true,
            Checked = _defaultToReturn,
            Margin = new Padding(0, 0, 25, 0),
            Cursor = Cursors.Hand
        };
        _rbExchangeSwap = new RadioButton
        {
            Text = "🔄 Product Exchange / Swap (Replace with One or Multiple Items)",
            UseMnemonic = false,
            Font = new Font("Segoe UI Variable", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Checked = !_defaultToReturn,
            Margin = new Padding(0),
            Cursor = Cursors.Hand
        };
        _rbReturnRefund.CheckedChanged += (s, e) => UpdateModeUI();
        _rbExchangeSwap.CheckedChanged += (s, e) => UpdateModeUI();

        pnlMode.Controls.Add(_rbReturnRefund);
        pnlMode.Controls.Add(_rbExchangeSwap);

        // ── Studio Row 1: Selected Item Banner + Return Qty ──
        _pnlSelectedBanner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 38,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(12, 4, 12, 4),
            Margin = new Padding(0, 0, 0, 6)
        };
        _pnlSelectedBanner.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlSelectedBanner.Width - 1, _pnlSelectedBanner.Height - 1);
        };

        var bannerTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        bannerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        bannerTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bannerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95F));

        _lblOriginalProduct = new Label
        {
            Text = "👉 Please click an item in the table above to proceed with return or exchange.",
            UseMnemonic = false,
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };

        _lblReturnQtyTitle = new Label
        {
            Text = "Return Qty *:",
            UseMnemonic = false,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            Margin = new Padding(10, 0, 6, 0),
            AutoSize = true
        };

        _numReturnQty = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 9999,
            Value = 1,
            Font = AppTheme.FontHeading,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = HorizontalAlignment.Center,
            Margin = new Padding(0, 2, 0, 2)
        };
        _numReturnQty.ValueChanged += (_, __) => UpdateCalculations();

        bannerTable.Controls.Add(_lblOriginalProduct, 0, 0);
        bannerTable.Controls.Add(_lblReturnQtyTitle, 1, 0);
        bannerTable.Controls.Add(_numReturnQty, 2, 0);
        _pnlSelectedBanner.Controls.Add(bannerTable);

        // ── Studio Row 2: Exchange Filters (Category Dropdown + Search Box) ──
        _pnlFiltersRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 2,
            Height = 56,
            Margin = new Padding(0, 0, 0, 4),
            Padding = new Padding(0),
            Visible = !_defaultToReturn
        };
        _pnlFiltersRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        _pnlFiltersRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        _pnlFiltersRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
        _pnlFiltersRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));

        _lblCategoryFilter = new Label
        {
            Text = "📂 Filter by Category:",
            UseMnemonic = false,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0, 0, 10, 0)
        };
        _cmbCategory = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0)
        };
        _cmbCategory.SelectedIndexChanged += (s, e) => FilterReplacementProducts();

        _lblSearchProd = new Label
        {
            Text = "🔍 Search Replacement Product by Name / Barcode:",
            UseMnemonic = false,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0)
        };
        _txtSearchProduct = new TextBox
        {
            Font = AppTheme.FontInput,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            PlaceholderText = "Type product name, barcode, or brand...",
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };
        _txtSearchProduct.TextChanged += (s, e) => FilterReplacementProducts();

        _pnlFiltersRow.Controls.Add(_lblCategoryFilter, 0, 0);
        _pnlFiltersRow.Controls.Add(_cmbCategory, 0, 1);
        _pnlFiltersRow.Controls.Add(_lblSearchProd, 1, 0);
        _pnlFiltersRow.Controls.Add(_txtSearchProduct, 1, 1);

        // ── Studio Row 3: Add Replacement Item (Product Dropdown, Unit Price, Qty & Add Button) ──
        _inputsTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 4,
            RowCount = 2,
            Height = 58,
            Margin = new Padding(0, 0, 0, 6),
            Padding = new Padding(0)
        };
        _inputsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F)); // Replacement Product
        _inputsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F)); // Unit Price
        _inputsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14F)); // Quantity
        _inputsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F)); // Add Button
        _inputsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        _inputsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));

        // Col 0: Replacement Product
        _lblNewProductTitle = new Label
        {
            Text = "Replacement Product (Item customer takes) *:",
            UseMnemonic = false,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0, 0, 10, 0)
        };
        _cmbNewProduct = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0)
        };
        _cmbNewProduct.SelectedIndexChanged += (s, e) => OnReplacementProductSelected();

        // Col 1: Unit Price (PKR)
        _lblUnitPriceTitle = new Label
        {
            Text = "Unit Price (PKR) *:",
            UseMnemonic = false,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0, 0, 10, 0)
        };
        _txtUnitPrice = new TextBox
        {
            Font = AppTheme.FontInput,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0)
        };
        _txtUnitPrice.Leave += (s, e) =>
        {
            if (_cmbNewProduct.SelectedItem is ProductDropdownItem pItem && pItem.Product != null)
            {
                var txt = _txtUnitPrice.Text.Trim();
                if (!string.IsNullOrEmpty(txt) && decimal.TryParse(txt, out decimal val))
                {
                    if (val < pItem.Product.SellingPrice)
                    {
                        // Silently auto-replace with base product price if entered price is lower than base price
                        _txtUnitPrice.Text = pItem.Product.SellingPrice.ToString("0.##");
                    }
                }
            }
        };
        _txtUnitPrice.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddReplacementItem();
            }
        };

        // Col 2: Quantity
        _lblQtyTitle = new Label
        {
            Text = "Qty *:",
            UseMnemonic = false,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0, 0, 10, 0)
        };
        _numQty = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 9999,
            Value = 1,
            Font = AppTheme.FontHeading,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = HorizontalAlignment.Center,
            Margin = new Padding(0, 0, 10, 0)
        };

        // Col 3: Add Replacement Item Button
        var lblEmptyAction = new Label { Text = "", Dock = DockStyle.Fill };
        _btnAddReplacement = new Button
        {
            Text = "＋ Add to List",
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            Height = 32,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(0)
        };
        AppTheme.StylePrimaryButton(_btnAddReplacement);
        _btnAddReplacement.Click += (s, e) => AddReplacementItem();

        _pnlReturnInfoCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 6, 12, 6),
            Margin = new Padding(0),
            Visible = false
        };
        _pnlReturnInfoCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlReturnInfoCard.Width - 1, _pnlReturnInfoCard.Height - 1);
        };
        _lblReturnInfoText = new Label
        {
            Text = "ℹ️ Pure Cash Return: Customer will receive cash refund for the returned units. Units will be restored to store inventory.",
            UseMnemonic = false,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };
        _pnlReturnInfoCard.Controls.Add(_lblReturnInfoText);

        // Row 0 Controls
        _inputsTable.Controls.Add(_lblNewProductTitle, 0, 0);
        _inputsTable.Controls.Add(_lblUnitPriceTitle, 1, 0);
        _inputsTable.Controls.Add(_lblQtyTitle, 2, 0);
        _inputsTable.Controls.Add(lblEmptyAction, 3, 0);

        // Row 1 Controls
        _inputsTable.Controls.Add(_cmbNewProduct, 0, 1);
        _inputsTable.Controls.Add(_txtUnitPrice, 1, 1);
        _inputsTable.Controls.Add(_numQty, 2, 1);
        _inputsTable.Controls.Add(_btnAddReplacement, 3, 1);

        // Policy Info Card (Replaces in Return Mode)
        _inputsTable.Controls.Add(_pnlReturnInfoCard, 0, 0);
        _inputsTable.SetRowSpan(_pnlReturnInfoCard, 2);
        _inputsTable.SetColumnSpan(_pnlReturnInfoCard, 4);

        // ── Studio Row 4: Multi-Item Replacement Basket Grid ──
        _pnlReplacementsContainer = new Panel
        {
            Dock = DockStyle.Top,
            Height = 135,
            Margin = new Padding(0, 0, 0, 6),
            Padding = new Padding(0),
            Visible = !_defaultToReturn
        };

        var pnlRepTop = new Panel
        {
            Dock = DockStyle.Top,
            Height = 22,
            Margin = new Padding(0)
        };
        var lblRepTopTitle = new Label
        {
            Text = "🛒 Replacement Items Selected (Customer takes in exchange):",
            UseMnemonic = false,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        };
        pnlRepTop.Controls.Add(lblRepTopTitle);

        _gridReplacements = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 32 },
            ColumnHeadersHeight = 30,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Padding = new Padding(6, 0, 6, 0)
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            }
        };

        _gridReplacements.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColProdId", HeaderText = "ID", FillWeight = 30, Visible = false });
        _gridReplacements.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColProdName", HeaderText = "Replacement Item (Customer Takes)", FillWeight = 200 });
        _gridReplacements.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColReplacedItem", HeaderText = "Replacing (Returned Item)", FillWeight = 190 });
        _gridReplacements.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColUnitPrice", HeaderText = "Unit Price (PKR)", FillWeight = 95, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridReplacements.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColQty", HeaderText = "Qty", FillWeight = 50, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _gridReplacements.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColTotal", HeaderText = "Total (PKR)", FillWeight = 100, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridReplacements.Columns.Add(new DataGridViewButtonColumn { Name = "ColRemove", HeaderText = "Action", FillWeight = 65, Text = "❌ Remove", UseColumnTextForButtonValue = true });

        _gridReplacements.CellContentClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == _gridReplacements.Columns["ColRemove"].Index)
            {
                if (_gridReplacements.Rows[e.RowIndex].Tag is ReplacementBasketItem item)
                {
                    _replacementBasket.Remove(item);
                    RefreshReplacementGrid();
                    UpdateCalculations();
                }
            }
        };

        _pnlReplacementsContainer.Controls.Add(_gridReplacements);
        _pnlReplacementsContainer.Controls.Add(pnlRepTop);

        // ── Studio Row 5: Live Financial & Restock Impact Summary Box ──
        _pnlSummaryCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(12, 6, 12, 6),
            Margin = new Padding(0, 0, 0, 6)
        };
        _pnlSummaryCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlSummaryCard.Width - 1, _pnlSummaryCard.Height - 1);
        };

        _lblFinancialSummary = new Label
        {
            Text = "Please select an item from the invoice table above.",
            UseMnemonic = false,
            ForeColor = AppTheme.TextSecondary,
            Font = new Font("Segoe UI Variable", 11f, FontStyle.Bold),
            Location = new Point(12, 6),
            AutoSize = true
        };
        _lblInventorySummary = new Label
        {
            Text = "Restock details will be calculated automatically.",
            UseMnemonic = false,
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.FontSmall,
            Location = new Point(12, 34),
            AutoSize = true
        };
        _pnlSummaryCard.Controls.Add(_lblFinancialSummary);
        _pnlSummaryCard.Controls.Add(_lblInventorySummary);

        // ── Studio Row 6: Reason & Notes Input ──
        var pnlNotesTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 2,
            Height = 56,
            Margin = new Padding(0, 0, 0, 8),
            Padding = new Padding(0)
        };
        pnlNotesTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        pnlNotesTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));

        var lblNotes = new Label
        {
            Text = "Return / Exchange Reason & Notes (Optional):",
            UseMnemonic = false,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0)
        };

        _txtNotes = new TextBox
        {
            Font = AppTheme.FontInput,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            PlaceholderText = "e.g. Defective product, customer wanted money back, size/color swap...",
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };

        pnlNotesTable.Controls.Add(lblNotes, 0, 0);
        pnlNotesTable.Controls.Add(_txtNotes, 0, 1);

        // ── Studio Row 7: Action Buttons Footer ──
        var pnlButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        _btnProcess = new Button
        {
            Text = "✔ Process Return & Cash Refund",
            UseMnemonic = false,
            Width = 420,
            Height = 40,
            Font = AppTheme.FontButton,
            Margin = new Padding(0, 0, 14, 0)
        };
        AppTheme.StylePrimaryButton(_btnProcess);
        _btnProcess.Click += async (_, __) => await ProcessActionAsync();

        _btnCancel = new Button
        {
            Text = "Cancel",
            UseMnemonic = false,
            Width = 120,
            Height = 40,
            Font = AppTheme.FontButton,
            Margin = new Padding(0)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

        pnlButtons.Controls.Add(_btnProcess);
        pnlButtons.Controls.Add(_btnCancel);

        // Add all studio rows
        studioLayout.Controls.Add(pnlMode, 0, 0);
        studioLayout.Controls.Add(_pnlSelectedBanner, 0, 1);
        studioLayout.Controls.Add(_pnlFiltersRow, 0, 2);
        studioLayout.Controls.Add(_inputsTable, 0, 3);
        studioLayout.Controls.Add(_pnlReplacementsContainer, 0, 4);
        studioLayout.Controls.Add(_pnlSummaryCard, 0, 5);
        studioLayout.Controls.Add(pnlNotesTable, 0, 6);
        studioLayout.Controls.Add(pnlButtons, 0, 7);

        actionCard.Controls.Add(studioLayout);

        // Root layout
        mainLayout.Controls.Add(pnlHeaderCard, 0, 0);
        mainLayout.Controls.Add(gridContainer, 0, 1);
        mainLayout.Controls.Add(actionCard, 0, 2);

        Controls.Add(mainLayout);

        UpdateModeUI();
    }

    private decimal GetEffectiveUnitPrice(SaleItemDto item)
    {
        if (_currentSale == null || _currentSale.SubTotal <= 0) 
            return item.UnitPrice;

        decimal ratio = _currentSale.TotalAmount / _currentSale.SubTotal;
        return Math.Round(item.UnitPrice * ratio, 2, MidpointRounding.AwayFromZero);
    }

    private void OnScopeChanged()
    {
        bool isFullInvoice = _chkReturnAll.Checked;

        if (isFullInvoice)
        {
            _rbReturnRefund.Checked = true;
            _rbExchangeSwap.Enabled = false;
            _lblOriginalProduct.Text = _currentSale != null
                ? $"📦 Scope: Full Invoice Return (Invoice: {_currentSale.InvoiceNumber})  |  Total Purchased Items: {_currentSale.Items.Count}  |  Invoice Value: {UIHelper.FormatCurrency(_currentSale.TotalAmount)}"
                : "📦 Scope: Full Invoice Return (All Purchased Items)";
            _lblOriginalProduct.ForeColor = AppTheme.AccentWarning;
            _lblReturnQtyTitle.Visible = false;
            _numReturnQty.Visible = false;
        }
        else
        {
            _rbExchangeSwap.Enabled = true;
            _lblReturnQtyTitle.Visible = true;
            _numReturnQty.Visible = true;
            if (_selectedItem != null)
            {
                decimal effectivePrice = GetEffectiveUnitPrice(_selectedItem);
                _lblOriginalProduct.Text = $"📦 Selected Item: {_selectedItem.ProductName}   |   Paid Unit Price: {UIHelper.FormatCurrency(effectivePrice)}   |   Purchased Qty: {_selectedItem.Quantity}";
                _lblOriginalProduct.ForeColor = AppTheme.TextPrimary;
            }
            else
            {
                _lblOriginalProduct.Text = "👉 Please click an item in the table above to proceed with return or exchange.";
                _lblOriginalProduct.ForeColor = AppTheme.TextSecondary;
            }
        }

        UpdateModeUI();
    }

    private void UpdateModeUI()
    {
        bool isFullInvoice = _chkReturnAll.Checked;
        bool isReturn = _rbReturnRefund.Checked || isFullInvoice;

        _pnlFiltersRow.Visible = !isReturn && !isFullInvoice;
        _lblNewProductTitle.Visible = !isReturn && !isFullInvoice;
        _cmbNewProduct.Visible = !isReturn && !isFullInvoice;
        _lblUnitPriceTitle.Visible = !isReturn && !isFullInvoice;
        _txtUnitPrice.Visible = !isReturn && !isFullInvoice;
        _lblQtyTitle.Visible = !isReturn && !isFullInvoice;
        _numQty.Visible = !isReturn && !isFullInvoice;
        _btnAddReplacement.Visible = !isReturn && !isFullInvoice;
        _pnlReplacementsContainer.Visible = !isReturn && !isFullInvoice;
        _pnlReturnInfoCard.Visible = isReturn || isFullInvoice;

        if (isFullInvoice)
        {
            _lblReturnQtyTitle.Visible = false;
            _numReturnQty.Visible = false;
            _lblReturnInfoText.Text = _currentSale != null
                ? $"ℹ️ Full Invoice Return: All {_currentSale.Items.Count} item(s) from invoice '{_currentSale.InvoiceNumber}' will be marked returned and restocked. Full cash refund of {UIHelper.FormatCurrency(_currentSale.TotalAmount)} will be refunded."
                : "ℹ️ Full Invoice Return: All purchased items will be returned to store inventory and full amount refunded.";
            _btnProcess.Text = _currentSale != null
                ? $"✔ Process Full Invoice Return ({UIHelper.FormatCurrency(_currentSale.TotalAmount)})"
                : "✔ Process Full Invoice Return";
            _lblFinancialSummary.ForeColor = AppTheme.AccentSuccess;
        }
        else
        {
            _lblReturnQtyTitle.Visible = true;
            _numReturnQty.Visible = true;
            _lblReturnInfoText.Text = "ℹ️ Pure Cash Return: Customer will receive cash refund for the returned units. Units will be restored to store inventory.";

            if (_selectedItem != null)
            {
                _numReturnQty.Maximum = Math.Max(1, _selectedItem.Quantity);
                if (_numReturnQty.Value > _numReturnQty.Maximum) _numReturnQty.Value = _numReturnQty.Maximum;
            }

            if (isReturn)
            {
                _btnProcess.Text = "✔ Process Return & Cash Refund";
                _lblFinancialSummary.ForeColor = AppTheme.AccentSuccess;
            }
            else
            {
                _btnProcess.Text = _replacementBasket.Count > 0
                    ? $"✔ Process Product Exchange ({_replacementBasket.Count} item(s))"
                    : "✔ Process Product Exchange";
            }
        }

        UpdateCalculations();
    }

    private void OnReplacementProductSelected()
    {
        var item = _cmbNewProduct.SelectedItem as ProductDropdownItem;
        if (item?.Product != null)
        {
            int maxStock = item.Product.CurrentStock > 0 ? item.Product.CurrentStock : 9999;
            _numQty.Maximum = Math.Max(1, maxStock);
            _numQty.Value = 1;
            _txtUnitPrice.Text = "";
        }
    }

    private void AddReplacementItem()
    {
        if (_selectedItem is null)
        {
            UIHelper.ShowWarning("Please select an item from the purchased invoice table first.");
            return;
        }

        if (_cmbNewProduct.SelectedItem is not ProductDropdownItem item || item.Product is null)
        {
            UIHelper.ShowWarning("Please select a replacement product from the dropdown.");
            return;
        }

        var prod = item.Product;
        int qty = (int)_numQty.Value;
        if (qty <= 0)
        {
            UIHelper.ShowWarning("Quantity must be at least 1.");
            return;
        }

        // Silent replacement if user price is empty or less than base product price
        decimal unitPrice = prod.SellingPrice;
        if (decimal.TryParse(_txtUnitPrice.Text.Trim(), out decimal enteredPrice))
        {
            if (enteredPrice >= prod.SellingPrice)
            {
                unitPrice = enteredPrice;
            }
            else
            {
                unitPrice = prod.SellingPrice;
            }
        }
        else
        {
            unitPrice = prod.SellingPrice;
        }

        var existing = _replacementBasket.FirstOrDefault(b => b.ProductId == prod.Id && b.UnitPrice == unitPrice);
        if (existing != null)
        {
            int newQty = existing.Quantity + qty;
            if (prod.CurrentStock > 0 && newQty > prod.CurrentStock)
            {
                UIHelper.ShowWarning($"Cannot add {qty} more. Total requested ({newQty}) exceeds available inventory stock ({prod.CurrentStock}).");
                return;
            }
            existing.Quantity = newQty;
            existing.UnitPrice = unitPrice;
            existing.BasePrice = prod.SellingPrice;
            existing.OriginalProductId = _selectedItem.ProductId ?? 0;
            existing.OriginalProductName = _selectedItem.ProductName;
        }
        else
        {
            if (prod.CurrentStock > 0 && qty > prod.CurrentStock)
            {
                UIHelper.ShowWarning($"Requested quantity ({qty}) exceeds available stock ({prod.CurrentStock}).");
                return;
            }

            _replacementBasket.Add(new ReplacementBasketItem
            {
                ProductId = prod.Id,
                ProductName = prod.Name,
                OriginalProductId = _selectedItem.ProductId ?? 0,
                OriginalProductName = _selectedItem.ProductName,
                BasePrice = prod.SellingPrice,
                UnitPrice = unitPrice,
                Quantity = qty,
                MaxAvailableStock = prod.CurrentStock
            });
        }

        _txtUnitPrice.Text = "";
        _numQty.Value = 1;
        RefreshReplacementGrid();
        UpdateCalculations();
    }

    private void RefreshReplacementGrid()
    {
        _gridReplacements.Rows.Clear();
        foreach (var item in _replacementBasket)
        {
            string replacedInfo = string.IsNullOrWhiteSpace(item.OriginalProductName)
                ? "—"
                : $"In exchange for '{item.OriginalProductName}'";

            int rowIdx = _gridReplacements.Rows.Add(
                item.ProductId,
                item.ProductName,
                replacedInfo,
                UIHelper.FormatCurrency(item.UnitPrice),
                item.Quantity.ToString("N0"),
                UIHelper.FormatCurrency(item.TotalPrice),
                "❌ Remove"
            );
            _gridReplacements.Rows[rowIdx].Tag = item;
        }

        _btnProcess.Text = _replacementBasket.Count > 0
            ? $"✔ Process Product Exchange ({_replacementBasket.Count} item(s))"
            : "✔ Process Product Exchange";
    }

    public async Task LoadProductsAsync() => await LoadDataAsync();

    public async Task LoadDataAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            var productsTask = _productService.GetAllAsync();
            var categoriesTask = _categoryService.GetAllAsync();

            await Task.WhenAll(productsTask, categoriesTask);

            _allProducts = (await productsTask).ToList();
            _allCategories = (await categoriesTask).ToList();

            void Populate()
            {
                _cmbCategory.Items.Clear();
                _cmbCategory.Items.Add(new CategoryDropdownItem(0, $"All Categories ({_allProducts.Count} products)"));
                foreach (var cat in _allCategories.OrderBy(c => c.Name))
                {
                    int count = _allProducts.Count(p => p.CategoryId == cat.Id);
                    _cmbCategory.Items.Add(new CategoryDropdownItem(cat.Id, $"{cat.Name} ({count} items)"));
                }
                if (_cmbCategory.Items.Count > 0)
                {
                    _cmbCategory.SelectedIndex = 0;
                }

                FilterReplacementProducts();
            }

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(Populate));
            }
            else
            {
                Populate();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load products and categories: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterReplacementProducts()
    {
        if (_isFiltering) return;
        _isFiltering = true;

        try
        {
            int selectedCategoryId = (_cmbCategory.SelectedItem as CategoryDropdownItem)?.Id ?? 0;
            string query = _txtSearchProduct.Text.Trim().ToLowerInvariant();

            var filtered = _allProducts.AsEnumerable();

            if (selectedCategoryId > 0)
            {
                filtered = filtered.Where(p => p.CategoryId == selectedCategoryId);
            }

            if (!string.IsNullOrWhiteSpace(query))
            {
                filtered = filtered.Where(p =>
                    (p.Name != null && p.Name.ToLowerInvariant().Contains(query)) ||
                    (!string.IsNullOrEmpty(p.Barcode) && p.Barcode.ToLowerInvariant().Contains(query)) ||
                    (!string.IsNullOrEmpty(p.BrandName) && p.BrandName.ToLowerInvariant().Contains(query))
                );
            }

            var list = filtered.OrderBy(p => p.Name).ToList();

            _cmbNewProduct.Items.Clear();
            foreach (var product in list)
            {
                _cmbNewProduct.Items.Add(new ProductDropdownItem(product));
            }

            if (_cmbNewProduct.Items.Count > 0)
            {
                _cmbNewProduct.SelectedIndex = 0;
                OnReplacementProductSelected();
            }
        }
        finally
        {
            _isFiltering = false;
        }
    }

    private async Task SearchInvoiceAsync()
    {
        var inv = _txtInvoice.Text.Trim();
        if (string.IsNullOrWhiteSpace(inv))
        {
            UIHelper.ShowWarning("Please enter an invoice number to look up.");
            _txtInvoice.Focus();
            return;
        }

        try
        {
            _currentSale = await _saleService.GetByInvoiceNumberAsync(inv);
            if (_currentSale is null)
            {
                UIHelper.ShowWarning($"Invoice '{inv}' was not found in the system.");
                _lblInvoiceSummary.Text = $"❌ Invoice '{inv}' not found.";
                _lblInvoiceSummary.ForeColor = AppTheme.AccentDanger;
                return;
            }

            string cust = string.IsNullOrWhiteSpace(_currentSale.CustomerName) ? "Walk-in Customer" : _currentSale.CustomerName;
            _lblInvoiceSummary.Text = $"📄 Invoice: {_currentSale.InvoiceNumber}  •  👤 Customer: {cust}  •  📅 Date: {_currentSale.SaleDate:dd MMM yyyy hh:mm tt}  •  💰 Total: {UIHelper.FormatCurrency(_currentSale.TotalAmount)}";
            _lblInvoiceSummary.ForeColor = AppTheme.TextPrimary;

            _gridSaleItems.Rows.Clear();
            foreach (var item in _currentSale.Items)
            {
                var warranty = item.WarrantyExpiresAt.HasValue
                    ? $"Expires: {item.WarrantyExpiresAt:dd MMM yyyy}"
                    : "No warranty";

                decimal effectivePrice = GetEffectiveUnitPrice(item);
                decimal totalItemPaid = Math.Round(effectivePrice * item.Quantity, 2, MidpointRounding.AwayFromZero);

                _gridSaleItems.Rows.Add(
                    item.ProductId,
                    item.ProductName,
                    item.Quantity.ToString("N0"),
                    UIHelper.FormatCurrency(effectivePrice),
                    UIHelper.FormatCurrency(totalItemPaid),
                    warranty
                );
            }

            if (_currentSale.Items.Any())
            {
                _gridSaleItems.Rows[0].Selected = true;
                GridSaleItems_SelectionChanged(null, EventArgs.Empty);
            }

            if (_chkReturnAll.Checked)
            {
                OnScopeChanged();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to look up invoice: {ex.Message}");
        }
    }

    private void GridSaleItems_SelectionChanged(object? sender, EventArgs e)
    {
        if (_currentSale is null || _gridSaleItems.CurrentRow is null) return;
        var idx = _gridSaleItems.CurrentRow.Index;
        if (idx < 0 || idx >= _currentSale.Items.Count) return;

        _selectedItem = _currentSale.Items[idx];

        if (!_chkReturnAll.Checked)
        {
            decimal effectivePrice = GetEffectiveUnitPrice(_selectedItem);
            _lblOriginalProduct.Text = $"📦 Selected Item: {_selectedItem.ProductName}   |   Paid Unit Price: {UIHelper.FormatCurrency(effectivePrice)}   |   Purchased Qty: {_selectedItem.Quantity}";
            _lblOriginalProduct.ForeColor = AppTheme.TextPrimary;

            _numReturnQty.Maximum = Math.Max(1, _selectedItem.Quantity);
            _numReturnQty.Value = 1;
        }

        UpdateCalculations();
    }

    private void UpdateCalculations()
    {
        if (_currentSale is null)
        {
            _lblFinancialSummary.Text = "Please search and select an invoice above.";
            _lblFinancialSummary.ForeColor = AppTheme.TextSecondary;
            _lblInventorySummary.Text = "Restock details will be calculated automatically.";
            _lblInventorySummary.ForeColor = AppTheme.TextSecondary;
            return;
        }

        bool isFullInvoice = _chkReturnAll.Checked;

        if (isFullInvoice)
        {
            decimal totalRefund = _currentSale.TotalAmount;
            int totalItemsCount = _currentSale.Items.Sum(i => i.Quantity);

            _lblFinancialSummary.Text = $"💰 Total Full Invoice Refund to Customer: {UIHelper.FormatCurrency(totalRefund)}";
            _lblFinancialSummary.ForeColor = AppTheme.AccentSuccess;

            var summaryItemList = string.Join(", ", _currentSale.Items.Select(i => $"+{i.Quantity} '{i.ProductName}'"));
            _lblInventorySummary.Text = $"📦 Restock Impact: All {totalItemsCount} units ({summaryItemList}) will be restored to store inventory.";
            _lblInventorySummary.ForeColor = AppTheme.AccentPrimary;
            _btnProcess.Text = $"✔ Process Full Invoice Return ({UIHelper.FormatCurrency(totalRefund)})";
            return;
        }

        if (_selectedItem is null)
        {
            _lblFinancialSummary.Text = "Please select an item from the invoice table above.";
            _lblFinancialSummary.ForeColor = AppTheme.TextSecondary;
            _lblInventorySummary.Text = "Restock details will be calculated automatically.";
            _lblInventorySummary.ForeColor = AppTheme.TextSecondary;
            return;
        }

        int returnQty = (int)_numReturnQty.Value;
        if (returnQty <= 0)
        {
            _lblFinancialSummary.Text = "Return quantity must be at least 1.";
            _lblFinancialSummary.ForeColor = AppTheme.AccentDanger;
            _lblInventorySummary.Text = "";
            return;
        }

        bool isReturn = _rbReturnRefund.Checked;
        decimal effectivePrice = GetEffectiveUnitPrice(_selectedItem);
        decimal returnCredit = Math.Round(effectivePrice * returnQty, 2, MidpointRounding.AwayFromZero);

        if (isReturn)
        {
            if (returnQty > _selectedItem.Quantity)
            {
                _lblFinancialSummary.Text = $"Return quantity exceeds purchased count (Max: {_selectedItem.Quantity}).";
                _lblFinancialSummary.ForeColor = AppTheme.AccentDanger;
                _lblInventorySummary.Text = "";
                return;
            }

            bool isAllReturned = (returnQty == _selectedItem.Quantity && _currentSale.Items.Count == 1);
            decimal refundTotal = isAllReturned ? _currentSale.TotalAmount : returnCredit;

            _lblFinancialSummary.Text = $"💰 Total Cash Refund to Customer: {UIHelper.FormatCurrency(refundTotal)}";
            _lblFinancialSummary.ForeColor = AppTheme.AccentSuccess;
            _lblInventorySummary.Text = $"📦 Restock: +{returnQty} '{_selectedItem.ProductName}' will be restored to store inventory.";
            _lblInventorySummary.ForeColor = AppTheme.AccentPrimary;
            _btnProcess.Text = $"✔ Process Return & Refund {UIHelper.FormatCurrency(refundTotal)}";
        }
        else
        {
            // Product Exchange / Swap with Multiple Replacement Items
            if (_replacementBasket.Count == 0)
            {
                _lblFinancialSummary.Text = $"Credit Available: {UIHelper.FormatCurrency(returnCredit)} ({returnQty}x '{_selectedItem.ProductName}'). Please add replacement item(s) above.";
                _lblFinancialSummary.ForeColor = AppTheme.TextPrimary;
                _lblInventorySummary.Text = $"📦 Restock on Exchange: +{returnQty} '{_selectedItem.ProductName}' incoming.";
                _lblInventorySummary.ForeColor = AppTheme.TextSecondary;
                _btnProcess.Text = "✔ Process Product Exchange";
                return;
            }

            decimal totalReplacementValue = _replacementBasket.Sum(i => i.TotalPrice);
            decimal netDiff = totalReplacementValue - returnCredit;

            if (netDiff > 0)
            {
                _lblFinancialSummary.Text = $"💵 Customer Pays Balance: +{UIHelper.FormatCurrency(netDiff)}  (Replacements: {UIHelper.FormatCurrency(totalReplacementValue)} - Return Credit: {UIHelper.FormatCurrency(returnCredit)})";
                _lblFinancialSummary.ForeColor = AppTheme.AccentWarning;
            }
            else if (netDiff < 0)
            {
                _lblFinancialSummary.Text = $"💰 Store Refunds Customer: -{UIHelper.FormatCurrency(Math.Abs(netDiff))}  (Return Credit: {UIHelper.FormatCurrency(returnCredit)} - Replacements: {UIHelper.FormatCurrency(totalReplacementValue)})";
                _lblFinancialSummary.ForeColor = AppTheme.AccentSuccess;
            }
            else
            {
                _lblFinancialSummary.Text = $"⚖️ Even Exchange ({UIHelper.FormatCurrency(returnCredit)} matched)";
                _lblFinancialSummary.ForeColor = AppTheme.AccentPrimary;
            }

            var outSummary = string.Join(", ", _replacementBasket.Select(b => $"-{b.Quantity} '{b.ProductName}'"));
            _lblInventorySummary.Text = $"📦 Restock: +{returnQty} '{_selectedItem.ProductName}' in  |  Outgoing: {outSummary}.";
            _lblInventorySummary.ForeColor = AppTheme.TextSecondary;
            _btnProcess.Text = $"✔ Process Product Exchange ({_replacementBasket.Count} item(s))";
        }
    }

    private async Task ProcessActionAsync()
    {
        if (_currentSale is null)
        {
            UIHelper.ShowWarning("Please search and select an invoice first.");
            return;
        }

        bool isFullInvoice = _chkReturnAll.Checked;

        if (isFullInvoice)
        {
            decimal totalRefund = _currentSale.TotalAmount;
            int totalItemsCount = _currentSale.Items.Sum(i => i.Quantity);

            var confirm = MessageBox.Show(
                $"Confirm Full Invoice Return for '{_currentSale.InvoiceNumber}'?\n\n" +
                $"• Store will refund cash: {UIHelper.FormatCurrency(totalRefund)}\n" +
                $"• Inventory will be restocked: +{totalItemsCount} total units across all {_currentSale.Items.Count} invoice items",
                "Confirm Full Invoice Return",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes) return;

            try
            {
                _btnProcess.Enabled = false;

                string notes = string.IsNullOrWhiteSpace(_txtNotes.Text)
                    ? $"Full Invoice Return ({_currentSale.InvoiceNumber})"
                    : _txtNotes.Text.Trim();

                foreach (var saleItem in _currentSale.Items)
                {
                    decimal effectivePrice = GetEffectiveUnitPrice(saleItem);

                    await _exchangeService.ProcessReturnAsync(
                        originalSaleItemId: saleItem.Id,
                        originalProductId: saleItem.ProductId ?? 0,
                        customerId: _currentSale.CustomerId,
                        userId: SessionManager.CurrentUserId ?? 1,
                        quantity: saleItem.Quantity,
                        originalUnitPrice: effectivePrice,
                        notes: notes
                    );
                }

                UIHelper.ShowSuccess($"Full invoice return processed successfully!\n\nRefunded {UIHelper.FormatCurrency(totalRefund)} to customer.\nAll {totalItemsCount} units restocked to inventory.");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to process full invoice return: {ex.Message}");
            }
            finally
            {
                _btnProcess.Enabled = true;
            }
            return;
        }

        if (_selectedItem is null)
        {
            UIHelper.ShowWarning("Please select an item from the invoice.");
            return;
        }

        int returnQty = (int)_numReturnQty.Value;
        if (returnQty <= 0)
        {
            UIHelper.ShowWarning("Return quantity must be at least 1.");
            return;
        }

        bool isReturn = _rbReturnRefund.Checked;
        decimal singleEffectivePrice = GetEffectiveUnitPrice(_selectedItem);

        if (isReturn)
        {
            if (returnQty > _selectedItem.Quantity)
            {
                UIHelper.ShowWarning($"Return quantity must be between 1 and {_selectedItem.Quantity}.");
                return;
            }

            bool isAllReturned = (returnQty == _selectedItem.Quantity && _currentSale.Items.Count == 1);
            decimal refundTotal = isAllReturned ? _currentSale.TotalAmount : Math.Round(singleEffectivePrice * returnQty, 0, MidpointRounding.AwayFromZero);

            var confirm = MessageBox.Show(
                $"Confirm return of {returnQty}x '{_selectedItem.ProductName}'?\n\n" +
                $"• Store will refund cash: {UIHelper.FormatCurrency(refundTotal)}\n" +
                $"• Inventory will be restocked: +{returnQty} units",
                "Confirm Return & Refund",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes) return;

            try
            {
                _btnProcess.Enabled = false;
                decimal unitRefundPrice = isAllReturned ? (_currentSale.TotalAmount / returnQty) : singleEffectivePrice;

                await _exchangeService.ProcessReturnAsync(
                    originalSaleItemId: _selectedItem.Id,
                    originalProductId: _selectedItem.ProductId ?? 0,
                    customerId: _currentSale.CustomerId,
                    userId: SessionManager.CurrentUserId ?? 1,
                    quantity: returnQty,
                    originalUnitPrice: unitRefundPrice,
                    notes: string.IsNullOrWhiteSpace(_txtNotes.Text) ? "Product Return & Cash Refund" : _txtNotes.Text.Trim()
                );

                UIHelper.ShowSuccess($"Return processed successfully!\n\nRefunded {UIHelper.FormatCurrency(refundTotal)} to customer.\n+{returnQty} units restocked to inventory.");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to process return: {ex.Message}");
            }
            finally
            {
                _btnProcess.Enabled = true;
            }
        }
        else
        {
            if (_replacementBasket.Count == 0)
            {
                UIHelper.ShowWarning("Please select and add at least one replacement product to the list before proceeding with the exchange.");
                return;
            }

            decimal returnCredit = Math.Round(singleEffectivePrice * returnQty, 2, MidpointRounding.AwayFromZero);
            decimal totalReplacementValue = _replacementBasket.Sum(i => i.TotalPrice);
            decimal netDiff = totalReplacementValue - returnCredit;

            string financialDesc = netDiff > 0
                ? $"• Customer will PAY balance: +{UIHelper.FormatCurrency(netDiff)}"
                : netDiff < 0
                    ? $"• Store will REFUND cash: -{UIHelper.FormatCurrency(Math.Abs(netDiff))}"
                    : "• Even Exchange (No cash difference)";

            var replacementListStr = string.Join("\n", _replacementBasket.Select(b => $"  - {b.Quantity}x '{b.ProductName}' (replaces '{b.OriginalProductName}') @ {UIHelper.FormatCurrency(b.UnitPrice)} = {UIHelper.FormatCurrency(b.TotalPrice)}"));

            var confirm = MessageBox.Show(
                $"Confirm Exchange for {returnQty}x '{_selectedItem.ProductName}' (Credit: {UIHelper.FormatCurrency(returnCredit)})?\n\n" +
                $"Replacement Items ({_replacementBasket.Count}):\n{replacementListStr}\n\n" +
                $"{financialDesc}",
                "Confirm Multi-Item Exchange",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes) return;

            try
            {
                _btnProcess.Enabled = false;

                var repDtos = _replacementBasket.Select(b => new ReplacementItemDto(
                    b.ProductId,
                    b.ProductName,
                    b.Quantity,
                    b.UnitPrice
                )).ToList();

                var dto = new CreateMultiExchangeDto(
                    OriginalSaleItemId: _selectedItem.Id,
                    OriginalProductId: _selectedItem.ProductId ?? 0,
                    CustomerId: _currentSale.CustomerId,
                    UserId: SessionManager.CurrentUserId ?? 1,
                    ReturnQuantity: returnQty,
                    OriginalUnitPrice: singleEffectivePrice,
                    ReplacementItems: repDtos,
                    Notes: string.IsNullOrWhiteSpace(_txtNotes.Text) ? "Multi-Item Exchange" : _txtNotes.Text.Trim()
                );

                await _exchangeService.ProcessMultiExchangeAsync(dto);
                UIHelper.ShowSuccess($"Multi-item exchange processed successfully!\n\nInventory restocked for returned item, and deducted for {_replacementBasket.Count} replacement item(s).");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Exchange failed: {ex.Message}");
            }
            finally
            {
                _btnProcess.Enabled = true;
            }
        }
    }

    private sealed class ReplacementBasketItem
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int OriginalProductId { get; set; }
        public string OriginalProductName { get; set; } = string.Empty;
        public decimal BasePrice { get; set; }
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal TotalPrice => UnitPrice * Quantity;
        public int MaxAvailableStock { get; set; }
    }

    private sealed class ProductDropdownItem
    {
        public ProductDto Product { get; }
        public ProductDropdownItem(ProductDto product) => Product = product;
        public override string ToString()
        {
            string stockText = Product.CurrentStock > 0 ? $" (Stock: {Product.CurrentStock})" : " (Out of stock)";
            return $"{Product.Name}{stockText}";
        }
    }

    private sealed class CategoryDropdownItem
    {
        public int Id { get; }
        public string Name { get; }
        public CategoryDropdownItem(int id, string name)
        {
            Id = id;
            Name = name;
        }
        public override string ToString() => Name;
    }
}
