using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public partial class BillingForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ICategoryService _categoryService;
    private readonly IProductService _productService;
    private readonly ISaleService _saleService;

    // UI Controls
    private FlowLayoutPanel _pnlCategories = null!;
    private FlowLayoutPanel _pnlProducts = null!;
    private Label _lblNotFound = null!;
    private DataGridView _gridCart = null!;
    private TextBox _txtSearch = null!;
    private System.Windows.Forms.Timer _searchDebounceTimer = null!;
    private TextBox _txtBarcode = null!;
    private BarcodeScannerMessageFilter? _scannerFilter;
    private CheckBox _chkCustomerMode = null!;

    private Label _lblCartHeader = null!;
    private Label _lblCartCountBadge = null!;
    private Label _lblSubTotalTitle = null!;
    private Label _lblSubTotal = null!;
    private TextBox _txtDiscount = null!;
    private TextBox _txtReturnAmount = null!;
    private TextBox _txtTax = null!;
    private TextBox _txtPendingAmount = null!;
    private Label _lblTotal = null!;
    private TextBox _txtPaidAmount = null!;
    private TextBox _txtSplitCash = null!;
    private TextBox _txtSplitOnline = null!;
    private TableLayoutPanel _pnlPaidSingle = null!;
    private TableLayoutPanel _pnlPaidSplit = null!;
    private Label _lblChange = null!;

    private Button _btnCash = null!;
    private Button _btnCard = null!;
    private Button _btnSplit = null!;
    private Button _btnPayLater = null!;
    private bool _isUpdatingSplit = false;
    private Button _btnComplete = null!;
    private Button _btnClearCart = null!;
    private Button _btnAddOutsource = null!;

    // State
    private bool _isLoading = false;
    private bool _isInitializing = true;
    private int _displayLimit = 30;
    private List<CategoryDto> _categories = new();
    private List<ProductDto> _allProducts = new();
    private (ProductDto Product, string LowerName, int CategoryId)[] _indexedProducts = Array.Empty<(ProductDto, string, int)>();
    private readonly List<ProductTileControl> _tilePool = new();
    private Button? _btnLoadMore = null;
    private int? _selectedCategoryId = null;
    private BindingList<CartItem> _cart = new();
    private PaymentMethod _selectedPayment = PaymentMethod.Cash;
    private OnlinePaymentChannel _selectedOnlineChannel = OnlinePaymentChannel.EasyPaisa;
    private OrderType _selectedOrderType = OrderType.WalkIn;
    private ComboBox _cmbSalesman = null!;
    private ComboBox _cmbOrderType = null!;
    private ComboBox _cmbOnlineChannel = null!;

    public BillingForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _categoryService = serviceProvider.GetRequiredService<ICategoryService>();
        _productService = serviceProvider.GetRequiredService<IProductService>();
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        InitializeComponent();
        _scannerFilter = new BarcodeScannerMessageFilter(this);
        Application.AddMessageFilter(_scannerFilter);
        Disposed += (_, __) =>
        {
            if (_scannerFilter != null)
            {
                Application.RemoveMessageFilter(_scannerFilter);
                _scannerFilter = null;
            }
        };
        _isInitializing = false;
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Billing Terminal";
        BackColor = AppTheme.BackgroundDark;
        Font = AppTheme.FontBody;

        var mainSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel2,
            SplitterWidth = 1,
            BackColor = AppTheme.BorderDefault
        };

        this.Load += (s, e) =>
        {
            if (ClientSize.Width > 700)
                mainSplit.SplitterDistance = Math.Max(250, ClientSize.Width - 480);
        };

        this.SizeChanged += (s, e) =>
        {
            if (ClientSize.Width > 700)
                mainSplit.SplitterDistance = Math.Max(250, ClientSize.Width - 480);
        };

        // ==========================================
        // LEFT PANEL: Product Catalog (TableLayoutPanel)
        // ==========================================
        var leftTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(14),
            Margin = new Padding(0)
        };
        leftTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F)); // Row 0: Search, Barcode & Customer Mode
        leftTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F)); // Row 1: Category Pills with generous scrollbar room
        leftTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: Products Grid

        // Row 0: Search, Barcode & Customer Mode CheckBox & Load More Button
        var topBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = false,
            Margin = new Padding(0, 0, 0, 4)
        };

        _txtSearch = new TextBox { Width = 190, Font = new Font("Segoe UI", 11f) };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search products...");
        pnlSearch.Width = 190;
        pnlSearch.Margin = new Padding(0, 2, 8, 0);

        _searchDebounceTimer = new System.Windows.Forms.Timer { Interval = 60 };
        _searchDebounceTimer.Tick += (s, e) =>
        {
            _searchDebounceTimer.Stop();
            FilterProducts(resetLimit: true);
        };
        _txtSearch.TextChanged += (s, e) =>
        {
            _searchDebounceTimer.Stop();
            _searchDebounceTimer.Start();
        };

        _txtBarcode = new TextBox { Width = 150, Font = new Font("Segoe UI", 11f) };
        var pnlBc = AppTheme.WrapInputPanel(_txtBarcode, "||| Barcode...");
        pnlBc.Width = 150;
        pnlBc.Margin = new Padding(0, 2, 12, 0);
        _txtBarcode.KeyDown += async (s, e) =>
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab)
            {
                var scanned = _txtBarcode.Text;
                _txtBarcode.Clear();
                e.SuppressKeyPress = true;
                e.Handled = true;
                await ProcessBarcodeAsync(scanned);
                _txtBarcode.Focus();
            }
        };

        this.Load += (_, __) => FocusBarcodeBox();
        this.VisibleChanged += (_, __) => { if (this.Visible) FocusBarcodeBox(); };

        // Customer Mode Checkbox: When checked, hides product prices from the catalogue tiles
        _chkCustomerMode = new CheckBox
        {
            Text = "👤 Customer Mode",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Checked = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 10, 12, 0)
        };
        _chkCustomerMode.CheckedChanged += (s, e) => FilterProducts();

        _btnLoadMore = new Button
        {
            Text = "⚡ Load More Products",
            Height = 34,
            AutoSize = true,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Visible = false,
            Margin = new Padding(0, 4, 0, 0)
        };
        AppTheme.StyleSecondaryButton(_btnLoadMore);
        _btnLoadMore.Click += (s, e) =>
        {
            _displayLimit += 30;
            FilterProducts(resetLimit: false);
        };

        topBar.Controls.Add(pnlSearch);
        topBar.Controls.Add(pnlBc);
        topBar.Controls.Add(_chkCustomerMode);
        topBar.Controls.Add(_btnLoadMore);

        // Row 1: Categories
        _pnlCategories = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, 2, 0, 2),
            Margin = new Padding(0, 0, 0, 4)
        };

        // Row 2: Products
        _pnlProducts = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(0, 4, 0, 0),
            BackColor = AppTheme.BackgroundDark,
            Margin = new Padding(0)
        };
        try
        {
            typeof(FlowLayoutPanel).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, _pnlProducts, new object[] { true });
        }
        catch { }

        _lblNotFound = new Label
        {
            Text = "🔍  Product not found\n\nNo products in your catalog match your search.",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false,
            Size = new Size(400, 160),
            Margin = new Padding(0, 40, 0, 0),
            Visible = false
        };
        _pnlProducts.Controls.Add(_lblNotFound);
        _pnlProducts.SizeChanged += (_, _) => UpdateProductTileWidths();
        _pnlProducts.Layout += (_, _) => UpdateProductTileWidths();
        VisibleChanged += (_, _) => { if (Visible) UpdateProductTileWidths(); };

        leftTable.Controls.Add(topBar, 0, 0);
        leftTable.Controls.Add(_pnlCategories, 0, 1);
        leftTable.Controls.Add(_pnlProducts, 0, 2);

        // ==========================================
        // RIGHT PANEL: Cart & Checkout (TableLayoutPanel)
        // ==========================================
        var rightTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(12),
            Margin = new Padding(0)
        };
        rightTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F)); // Row 0: Cart Header
        rightTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 1: Cart Grid
        rightTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 375F)); // Row 2: Checkout Panel

        // Row 0: Cart Header
        var cartHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 4),
            BackColor = Color.Transparent
        };
        cartHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // "🛒 Cart"
        cartHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F)); // Count badge
        cartHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // "+ Outsource"
        cartHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // "Clear"
        cartHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _lblCartHeader = new Label
        {
            Text = "🛒 Cart",
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = true,
            Margin = new Padding(0, 0, 4, 0)
        };

        _lblCartCountBadge = new Label
        {
            Text = "0 items",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            BackColor = AppTheme.IsDarkMode ? AppTheme.BackgroundCard : Color.FromArgb(241, 245, 249),
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = true,
            Padding = new Padding(6, 3, 6, 3),
            Margin = new Padding(2, 4, 6, 4)
        };

        _btnAddOutsource = new Button
        {
            Text = "🤝 + Outsource",
            Height = 32,
            AutoSize = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 2, 4, 2),
            BackColor = Color.FromArgb(245, 158, 11),
            ForeColor = Color.Black,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        _btnAddOutsource.FlatAppearance.BorderSize = 0;
        _btnAddOutsource.Click += (s, e) => OpenAddOutsourceItemDialog();

        _btnClearCart = new Button
        {
            Text = "🗑️ Clear",
            Height = 32,
            AutoSize = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 2, 0, 2),
            Font = new Font("Segoe UI", 9f)
        };
        AppTheme.StyleSecondaryButton(_btnClearCart);
        _btnClearCart.Click += (s, e) =>
        {
            if (_cart.Any())
            {
                if (MessageBox.Show("Are you sure you want to clear all items from the cart?", "Clear Cart", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _cart.Clear();
                    UpdateCartGrid();
                    CalculateTotals();
                }
            }
        };

        cartHeader.Controls.Add(_lblCartHeader, 0, 0);
        cartHeader.Controls.Add(_lblCartCountBadge, 1, 0);
        cartHeader.Controls.Add(_btnAddOutsource, 2, 0);
        cartHeader.Controls.Add(_btnClearCart, 3, 0);

        // Row 1: Cart DataGrid
        _gridCart = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundPanel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundPanel,
                ForeColor = AppTheme.TextPrimary,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Font = AppTheme.FontBody
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft
            },
            RowTemplate = { Height = 38 },
            EditMode = DataGridViewEditMode.EditOnEnter,
            Margin = new Padding(0, 0, 0, 6)
        };
        _gridCart.CellClick += GridCart_CellClick;
        _gridCart.CellDoubleClick += GridCart_CellDoubleClick;
        _gridCart.CellValueChanged += GridCart_CellValueChanged;
        _gridCart.CellEndEdit += GridCart_CellEndEdit;
        _gridCart.DataError += (s, e) => { e.Cancel = true; };

        // Row 2: Non-overlapping Grid-based Checkout Panel
        var checkoutTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12),
            Margin = new Padding(0)
        };
        checkoutTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F)); // Row 0: Salesman & Order Type
        checkoutTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F)); // Row 1: SubTotal & Grand Total
        checkoutTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F)); // Row 2: Disc, Return, Tax
        checkoutTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F)); // Row 3: Cash, Online/Card, Pay Later buttons
        checkoutTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F)); // Row 4: Online Payment Channel Dropdown
        checkoutTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F)); // Row 5: Paid Amount & Change Due
        checkoutTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F)); // Row 6: Complete Order Button

        checkoutTable.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, checkoutTable.Width - 1, checkoutTable.Height - 1);
        };

        // Row 0: Salesman & Order Type
        var row0 = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        row0.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        row0.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        var pnlSalesman = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 5, 0) };
        var lblSalesman = new Label { Text = "Salesman", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbSalesman = new ComboBox { Location = new Point(0, 18), Width = 210, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        pnlSalesman.Controls.Add(lblSalesman);
        pnlSalesman.Controls.Add(_cmbSalesman);

        var pnlOrderType = new Panel { Dock = DockStyle.Fill, Margin = new Padding(5, 0, 0, 0) };
        var lblOrderType = new Label { Text = "Order Type", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbOrderType = new ComboBox { Location = new Point(0, 18), Width = 210, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbOrderType.Items.AddRange(new[] { "Walk In", "Online", "Phone Order" });
        _cmbOrderType.SelectedIndex = 0;
        _cmbOrderType.SelectedIndexChanged += (s, e) =>
        {

            _selectedOrderType = (OrderType)(_cmbOrderType.SelectedIndex + 1);
        };
        pnlOrderType.Controls.Add(lblOrderType);
        pnlOrderType.Controls.Add(_cmbOrderType);

        row0.Controls.Add(pnlSalesman, 0, 0);
        row0.Controls.Add(pnlOrderType, 1, 0);

        // Row 1: SubTotal & Grand Total (Highlighted Summary Bar)
        var rowSummary = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 2),
            BackColor = Color.Transparent
        };
        rowSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        rowSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        var pnlSub = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 0) };
        _lblSubTotalTitle = new Label { Text = "SubTotal", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _lblSubTotal = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = AppTheme.TextPrimary, Location = new Point(0, 18), AutoSize = true };
        pnlSub.Controls.Add(_lblSubTotalTitle);
        pnlSub.Controls.Add(_lblSubTotal);

        var pnlTot = new Panel { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 0, 0) };
        var lblTotT = new Label { Text = "Grand Total", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, Location = new Point(0, 0), AutoSize = true };
        _lblTotal = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, Location = new Point(0, 16), AutoSize = true };
        pnlTot.Controls.Add(lblTotT);
        pnlTot.Controls.Add(_lblTotal);

        rowSummary.Controls.Add(pnlSub, 0, 0);
        rowSummary.Controls.Add(pnlTot, 1, 0);

        // Row 2: Discount, Return, Tax & Pending Adjustments (4 balanced columns)
        var rowAdjustments = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 2)
        };
        rowAdjustments.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        rowAdjustments.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        rowAdjustments.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        rowAdjustments.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        var pnlDisc = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 2, 0) };
        var lblDisc = new Label { Text = "Disc", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _txtDiscount = new TextBox { Location = new Point(0, 18), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = "0", TextAlign = HorizontalAlignment.Right, Font = AppTheme.FontBody };
        _txtDiscount.TextChanged += (s, e) => CalculateTotals();
        _txtDiscount.Enter += (s, e) => { if (_txtDiscount.Text == "0") _txtDiscount.SelectAll(); };
        pnlDisc.Controls.Add(lblDisc);
        pnlDisc.Controls.Add(_txtDiscount);

        var pnlReturn = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 2, 0) };
        var lblReturn = new Label { Text = "Return", Font = AppTheme.FontSmall, ForeColor = Color.FromArgb(239, 68, 68), Location = new Point(0, 0), AutoSize = true };
        _txtReturnAmount = new TextBox { Location = new Point(0, 18), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = "0", TextAlign = HorizontalAlignment.Right, Font = AppTheme.FontBody };
        _txtReturnAmount.TextChanged += (s, e) => CalculateTotals();
        _txtReturnAmount.Enter += (s, e) => { if (_txtReturnAmount.Text == "0") _txtReturnAmount.SelectAll(); };
        pnlReturn.Controls.Add(lblReturn);
        pnlReturn.Controls.Add(_txtReturnAmount);

        var pnlTax = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 2, 0) };
        var lblTax = new Label { Text = "Tax (%)", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _txtTax = new TextBox { Location = new Point(0, 18), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = "0", TextAlign = HorizontalAlignment.Right, ReadOnly = true, Font = AppTheme.FontBody };
        _txtTax.TextChanged += (s, e) => CalculateTotals();
        pnlTax.Controls.Add(lblTax);
        pnlTax.Controls.Add(_txtTax);

        var pnlPending = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 0, 0) };
        var lblPending = new Label { Text = "Pending", Font = AppTheme.FontSmall, ForeColor = Color.FromArgb(234, 88, 12), Location = new Point(0, 0), AutoSize = true };
        _txtPendingAmount = new TextBox { Location = new Point(0, 18), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = "0", TextAlign = HorizontalAlignment.Right, Font = AppTheme.FontBody };
        _txtPendingAmount.TextChanged += (s, e) => CalculateTotals();
        _txtPendingAmount.Enter += (s, e) => { if (_txtPendingAmount.Text == "0") _txtPendingAmount.SelectAll(); };
        pnlPending.Controls.Add(lblPending);
        pnlPending.Controls.Add(_txtPendingAmount);

        rowAdjustments.Controls.Add(pnlDisc, 0, 0);
        rowAdjustments.Controls.Add(pnlReturn, 1, 0);
        rowAdjustments.Controls.Add(pnlTax, 2, 0);
        rowAdjustments.Controls.Add(pnlPending, 3, 0);

        // Row 3: Payment Method Selection (Cash, Online/Card, Split, Pay Later)
        var row2 = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 2, 0, 2)
        };
        row2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        row2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        row2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        row2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        _btnCash = new Button
        {
            Text = "✓ 💵 Cash",
            Dock = DockStyle.Fill,
            Height = 36,
            Margin = new Padding(0, 0, 2, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(_btnCash);
        _btnCash.Click += (s, e) => SelectPayment(PaymentMethod.Cash);

        _btnCard = new Button
        {
            Text = "💳 Online",
            Dock = DockStyle.Fill,
            Height = 36,
            Margin = new Padding(2, 0, 2, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(_btnCard);
        _btnCard.Click += (s, e) =>
        {
            if (_cmbOnlineChannel.SelectedIndex >= 0)
                _selectedOnlineChannel = (OnlinePaymentChannel)(_cmbOnlineChannel.SelectedIndex + 1);
            SelectPayment(PaymentMethod.Card);
        };

        _btnSplit = new Button
        {
            Text = "🔀 Split",
            Dock = DockStyle.Fill,
            Height = 36,
            Margin = new Padding(2, 0, 2, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(_btnSplit);
        _btnSplit.Click += (s, e) => SelectPayment(PaymentMethod.Split);

        _btnPayLater = new Button
        {
            Text = "⏳ Pay Later",
            Dock = DockStyle.Fill,
            Height = 36,
            Margin = new Padding(2, 0, 0, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(_btnPayLater);
        _btnPayLater.Click += (s, e) => SelectPayment(PaymentMethod.PayLater);

        row2.Controls.Add(_btnCash, 0, 0);
        row2.Controls.Add(_btnCard, 1, 0);
        row2.Controls.Add(_btnSplit, 2, 0);
        row2.Controls.Add(_btnPayLater, 3, 0);

        // Row 4: Online Channel Dropdown (EasyPaisa, JazzCash, Bank, Card, Other)
        var rowOnline = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 2, 0, 2)
        };
        rowOnline.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115F));
        rowOnline.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var lblOnlineChan = new Label
        {
            Text = "Online Provider:",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };

        _cmbOnlineChannel = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Margin = new Padding(2, 6, 0, 4)
        };
        _cmbOnlineChannel.Items.AddRange(new object[] { "📱 EasyPaisa", "📱 JazzCash", "🏦 Bank Transfer", "💳 Card / POS", "🌐 Other Online" });
        _cmbOnlineChannel.SelectedIndex = 0;
        _cmbOnlineChannel.SelectedIndexChanged += (s, e) =>
        {
            _selectedOnlineChannel = (OnlinePaymentChannel)(_cmbOnlineChannel.SelectedIndex + 1);
            if (_selectedPayment != PaymentMethod.Split)
                SelectPayment(PaymentMethod.Card);
        };

        rowOnline.Controls.Add(lblOnlineChan, 0, 0);
        rowOnline.Controls.Add(_cmbOnlineChannel, 1, 0);

        // Row 5: Paid (PKR) Input + Change Due (62% / 38% so Split Cash+Online has generous room)
        var row3 = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 2, 0, 2)
        };
        row3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        row3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));

        var pnlPaidHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };

        _pnlPaidSingle = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        _pnlPaidSingle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _pnlPaidSingle.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
        _pnlPaidSingle.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblPaid = new Label { Text = "Paid Amount (PKR)", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
        _txtPaidAmount = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = "0",
            TextAlign = HorizontalAlignment.Right,
            Font = AppTheme.FontBodyBold,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 1, 0, 0)
        };
        _txtPaidAmount.TextChanged += (s, e) => CalculateTotals();
        _pnlPaidSingle.Controls.Add(lblPaid, 0, 0);
        _pnlPaidSingle.Controls.Add(_txtPaidAmount, 0, 1);

        _pnlPaidSplit = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Visible = false,
            Margin = new Padding(0)
        };
        _pnlPaidSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        _pnlPaidSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        _pnlPaidSplit.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
        _pnlPaidSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblSplitCash = new Label { Text = "💵 Cash (PKR)", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
        var lblSplitOnline = new Label { Text = "💳 Online (PKR)", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(6, 0, 0, 0) };

        _txtSplitCash = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = "0",
            TextAlign = HorizontalAlignment.Right,
            Font = AppTheme.FontBodyBold,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 1, 6, 0)
        };
        _txtSplitCash.Enter += (s, e) => _txtSplitCash.SelectAll();
        _txtSplitCash.TextChanged += (s, e) => OnSplitCashChanged();

        _txtSplitOnline = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = "0",
            TextAlign = HorizontalAlignment.Right,
            Font = AppTheme.FontBodyBold,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(6, 1, 0, 0)
        };
        _txtSplitOnline.Enter += (s, e) => _txtSplitOnline.SelectAll();
        _txtSplitOnline.TextChanged += (s, e) => OnSplitOnlineChanged();

        _pnlPaidSplit.Controls.Add(lblSplitCash, 0, 0);
        _pnlPaidSplit.Controls.Add(lblSplitOnline, 1, 0);
        _pnlPaidSplit.Controls.Add(_txtSplitCash, 0, 1);
        _pnlPaidSplit.Controls.Add(_txtSplitOnline, 1, 1);

        pnlPaidHost.Controls.Add(_pnlPaidSingle);
        pnlPaidHost.Controls.Add(_pnlPaidSplit);

        var pnlChange = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6, 0, 0, 0)
        };
        pnlChange.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlChange.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
        pnlChange.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblChangeTitle = new Label { Text = "Change / Balance", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
        _lblChange = new Label
        {
            Text = "PKR 0",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        pnlChange.Controls.Add(lblChangeTitle, 0, 0);
        pnlChange.Controls.Add(_lblChange, 0, 1);

        row3.Controls.Add(pnlPaidHost, 0, 0);
        row3.Controls.Add(pnlChange, 1, 0);

        // Row 6: Complete Order
        _btnComplete = new Button
        {
            Text = "Complete Order  ✓",
            Dock = DockStyle.Fill,
            Height = 44,
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 4, 0, 0)
        };
        AppTheme.StylePrimaryButton(_btnComplete);
        _btnComplete.Click += async (s, e) => await CompleteOrderAsync();

        checkoutTable.Controls.Add(row0, 0, 0);
        checkoutTable.Controls.Add(rowSummary, 0, 1);
        checkoutTable.Controls.Add(rowAdjustments, 0, 2);
        checkoutTable.Controls.Add(row2, 0, 3);
        checkoutTable.Controls.Add(rowOnline, 0, 4);
        checkoutTable.Controls.Add(row3, 0, 5);
        checkoutTable.Controls.Add(_btnComplete, 0, 6);

        rightTable.Controls.Add(cartHeader, 0, 0);
        rightTable.Controls.Add(_gridCart, 0, 1);
        rightTable.Controls.Add(checkoutTable, 0, 2);

        mainSplit.Panel1.Controls.Add(leftTable);
        mainSplit.Panel2.Controls.Add(rightTable);

        Controls.Add(mainSplit);
    }

    public async Task LoadDataAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        try
        {
            _categories = (await _categoryService.GetAllAsync()).ToList();
            _allProducts = (await _productService.GetAllAsync()).ToList();

            // Pre-index products for instant, allocation-free search
            RebuildProductIndex();

            // Asynchronously warm up the in-memory thumbnail cache in the background
            _ = Task.Run(() =>
            {
                foreach (var p in _allProducts)
                {
                    if (!string.IsNullOrEmpty(p.ImagePath))
                    {
                        ImageCache.GetThumbnail(p.ImagePath);
                    }
                }
            });

            var settingService = _serviceProvider.GetRequiredService<ISettingService>();
            var settingsList = await settingService.GetAllAsync();
            var settings = settingsList.ToDictionary(s => s.Key, s => s.Value);
            string tax = settings.GetValueOrDefault("TaxPercent", "0") ?? "0";
            bool defaultCustomerMode = !bool.TryParse(settings.GetValueOrDefault("DefaultCustomerMode", "true"), out bool dcm) || dcm;

            var salesmanService = _serviceProvider.GetRequiredService<ISalesmanService>();
            var salesmen = (await salesmanService.GetAllAsync()).ToList();
            var sList = new List<SalesmanDto> { new SalesmanDto(0, "— None —", null, null, 0, true, 0) };
            sList.AddRange(salesmen);

            void UpdateUI()
            {
                _txtTax.Text = tax;
                _chkCustomerMode.Checked = defaultCustomerMode;
                _cmbSalesman.DataSource = null;
                _cmbSalesman.DisplayMember = "Name";
                _cmbSalesman.ValueMember = "Id";
                _cmbSalesman.DataSource = sList;

                BuildCategoryTabs();
                FilterProducts();
                UpdateCartGrid();
            }

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(UpdateUI));
            }
            else
            {
                UpdateUI();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load POS data: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void BuildCategoryTabs()
    {
        _pnlCategories.Controls.Clear();

        var btnAll = new Button
        {
            Text = "🏷️ All Categories",
            Tag = null
        };
        StyleCategoryPill(btnAll, _selectedCategoryId == null);
        btnAll.Click += (s, e) =>
        {
            _selectedCategoryId = null;
            HighlightCategoryButton(btnAll);
            FilterProducts(resetLimit: true);
        };
        _pnlCategories.Controls.Add(btnAll);

        foreach (var cat in _categories)
        {
            var btn = new Button
            {
                Text = cat.Name,
                Tag = cat.Id
            };
            StyleCategoryPill(btn, _selectedCategoryId == cat.Id);
            btn.Click += (s, e) =>
            {
                _selectedCategoryId = cat.Id;
                HighlightCategoryButton(btn);
                FilterProducts(resetLimit: true);
            };
            _pnlCategories.Controls.Add(btn);
        }
    }

    private void StyleCategoryPill(Button btn, bool isSelected)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.Height = 34;
        btn.AutoSize = true;
        btn.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        btn.Padding = new Padding(14, 2, 14, 2);
        btn.Margin = new Padding(0, 2, 8, 4);
        btn.Cursor = Cursors.Hand;

        if (isSelected)
        {
            btn.BackColor = AppTheme.AccentPrimary;
            btn.ForeColor = AppTheme.TextOnAccent;
            btn.FlatAppearance.BorderSize = 0;
        }
        else
        {
            btn.BackColor = AppTheme.BackgroundCard;
            btn.ForeColor = AppTheme.TextPrimary;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        }
    }

    private void HighlightCategoryButton(Button selected)
    {
        foreach (Control c in _pnlCategories.Controls)
        {
            if (c is Button b)
            {
                StyleCategoryPill(b, b == selected);
            }
        }
    }

    private void FilterProducts(bool resetLimit = false)
    {
        if (_pnlProducts == null) return;
        if (resetLimit) _displayLimit = 30;

        void Populate()
        {
            _pnlProducts.SuspendLayout();

            var searchTerm = _txtSearch.Text.Trim().ToLowerInvariant();
            bool hidePrices = _chkCustomerMode?.Checked ?? false;

            List<ProductDto> filtered;
            if (_indexedProducts.Length > 0)
            {
                if (string.IsNullOrEmpty(searchTerm))
                {
                    filtered = _selectedCategoryId.HasValue
                        ? _indexedProducts.Where(x => x.CategoryId == _selectedCategoryId.Value).Select(x => x.Product).ToList()
                        : _allProducts;
                }
                else
                {
                    filtered = _indexedProducts
                        .Where(x => (!_selectedCategoryId.HasValue || x.CategoryId == _selectedCategoryId.Value) && x.LowerName.Contains(searchTerm))
                        .Select(x => x.Product)
                        .ToList();
                }
            }
            else
            {
                filtered = _allProducts.Where(p =>
                    (!_selectedCategoryId.HasValue || p.CategoryId == _selectedCategoryId) &&
                    (string.IsNullOrEmpty(searchTerm) || p.Name.ToLower().Contains(searchTerm))
                ).ToList();
            }

            var toDisplay = filtered.Take(_displayLimit).ToList();

            // Recycle existing tiles or create new ones if needed
            for (int i = 0; i < toDisplay.Count; i++)
            {
                var p = toDisplay[i];
                int inCartQty = _cart.Where(c => c.ProductId == p.Id).Sum(c => c.Quantity);

                ProductTileControl tile;
                if (i < _tilePool.Count)
                {
                    tile = _tilePool[i];
                }
                else
                {
                    tile = new ProductTileControl();
                    tile.ProductClicked += (s, prod) => AddToCart(prod);
                    _tilePool.Add(tile);
                    _pnlProducts.Controls.Add(tile);
                }

                tile.Bind(p, hidePrices, inCartQty);
                if (!_pnlProducts.Controls.Contains(tile))
                {
                    _pnlProducts.Controls.Add(tile);
                }
            }

            // Hide unused tiles in the pool
            for (int i = toDisplay.Count; i < _tilePool.Count; i++)
            {
                _tilePool[i].Visible = false;
            }

            if (_lblNotFound != null)
            {
                if (toDisplay.Count == 0)
                {
                    _lblNotFound.Text = string.IsNullOrWhiteSpace(searchTerm)
                        ? "📦  No products found in this category."
                        : $"🔍  Product not found\n\nNo products match \"{_txtSearch?.Text?.Trim()}\".";
                    _lblNotFound.Width = Math.Max(300, _pnlProducts.ClientSize.Width - 24);
                    _lblNotFound.Visible = true;
                }
                else
                {
                    _lblNotFound.Visible = false;
                }
            }

            UpdateProductTileWidths();

            // Manage Top-Bar Load More button
            if (_btnLoadMore != null)
            {
                if (filtered.Count > _displayLimit)
                {
                    var remaining = filtered.Count - _displayLimit;
                    _btnLoadMore.Text = $"⚡ Load More (Showing {_displayLimit}/{filtered.Count} • +{Math.Min(30, remaining)})";
                    _btnLoadMore.Visible = true;
                }
                else
                {
                    _btnLoadMore.Visible = false;
                }
            }

            _pnlProducts.ResumeLayout(true);
        }

        if (InvokeRequired)
        {
            Invoke(new Action(Populate));
        }
        else
        {
            Populate();
        }
    }

    private bool _isAdjustingTileWidths = false;

    private void UpdateProductTileWidths()
    {
        if (_isAdjustingTileWidths || _pnlProducts == null || _pnlProducts.Width <= 0) return;

        _isAdjustingTileWidths = true;
        try
        {
            // Always base column math on Width minus VerticalScrollBarWidth so appearing/disappearing
            // scrollbars never cause the last column to wrap and leave a large right-side gap.
            int effectiveW = Math.Max(180, _pnlProducts.Width - _pnlProducts.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 8);
            int cols = Math.Max(1, effectiveW / 191);
            int tileW = Math.Max(155, (effectiveW / cols) - 16); // 16px = Left(8) + Right(8) margin

            if (_lblNotFound != null && _lblNotFound.Visible)
            {
                _lblNotFound.Width = Math.Max(300, effectiveW - 12);
            }

            foreach (var tile in _tilePool)
            {
                if (tile.Visible && tile.Width != tileW)
                {
                    tile.Width = tileW;
                }
            }
        }
        finally
        {
            _isAdjustingTileWidths = false;
        }
    }

    private void AddToCart(ProductDto product, bool fromBarcodeScan = false)
    {
        bool isCustomerMode = !fromBarcodeScan && (_chkCustomerMode?.Checked ?? false);

        // Check if this product has Color/Size variants defined!
        var activeVariants = product.Variants?.Where(v => v.IsActive).ToList();
        if (activeVariants != null && activeVariants.Count > 0)
        {
            using var dlg = new VariantSelectionDialog(product);
            if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedItems.Count == 0)
            {
                return;
            }

            var breakdownList = new List<VariantBreakdownDto>();
            var variantParts = new List<string>();
            int totalQty = 0;
            decimal totalAmount = 0m;
            decimal baseAmount = 0m;

            foreach (var item in dlg.SelectedItems)
            {
                int qty = item.Quantity;
                if (qty <= 0) continue;

                decimal itemBasePrice = item.BasePrice;
                decimal itemEffectivePrice = item.CustomPrice >= itemBasePrice ? item.CustomPrice : itemBasePrice;

                totalQty += qty;
                totalAmount += itemEffectivePrice * qty;
                baseAmount += itemBasePrice * qty;

                breakdownList.Add(new VariantBreakdownDto(
                    item.Variant.Id,
                    qty,
                    itemEffectivePrice,
                    item.Variant.Size,
                    item.Variant.Color
                ));

                variantParts.Add(FormatVariantPart(product, item.Variant, qty));
            }

            string variantSummary = string.Join(", ", variantParts);
            string displayName = $"{product.Name} ({variantSummary})";

            decimal unitPrice = totalQty > 0 ? (totalAmount / totalQty) : 0m;
            decimal basePrice = totalQty > 0 ? (baseAmount / totalQty) : 0m;

            var distinctPrices = breakdownList.Select(b => b.UnitPrice).Distinct().ToList();
            string priceSummary = string.Join(", ", distinctPrices.Select(p => p % 1 == 0 ? p.ToString("0") : p.ToString("0.##")));

            _cart.Add(new CartItem
            {
                ProductId = product.Id,
                ProductVariantId = dlg.SelectedItems.Count == 1 ? dlg.SelectedItems[0].Variant.Id : null,
                SelectedColor = dlg.SelectedItems.Count == 1 ? dlg.SelectedItems[0].Variant.Color : $"PRICES:{priceSummary}",
                SelectedSize = variantSummary,
                ProductName = displayName,
                Quantity = totalQty,
                BasePrice = basePrice,
                UnitPrice = unitPrice,
                CustomPriceDisplay = priceSummary,
                VariantBreakdown = breakdownList
            });

            CalculateTotals();
            UpdateCartGrid();
            return;
        }
        else
        {
            // Simple product without variants
            if (product.CurrentStock <= 0)
            {
                UIHelper.ShowWarning($"⚠️ '{product.Name}' is OUT OF STOCK (0 units available)!");
            }

            var existing = _cart.FirstOrDefault(c => c.ProductId == product.Id && c.ProductVariantId == null);
            if (existing != null)
            {
                existing.Quantity++;
                int index = _cart.IndexOf(existing);
                _cart.ResetItem(index);
            }
            else
            {
                _cart.Add(new CartItem
                {
                    ProductId = product.Id,
                    ProductVariantId = null,
                    SelectedColor = product.Color,
                    SelectedSize = product.Size,
                    ProductName = product.Name,
                    Quantity = 1,
                    BasePrice = product.PurchasePrice,
                    UnitPrice = isCustomerMode ? null : product.SellingPrice
                });
            }
        }

        CalculateTotals();
        UpdateCartGrid();

        // If in customer mode, automatically focus the new row's Price cell so user can immediately type!
        if (isCustomerMode && _gridCart.Rows.Count > 0)
        {
            int lastRow = _gridCart.Rows.Count - 1;
            if (_gridCart.Columns["Price"] != null)
            {
                _gridCart.CurrentCell = _gridCart.Rows[lastRow].Cells["Price"];
                _gridCart.BeginEdit(true);
            }
            else if (_gridCart.Columns["UnitPrice"] != null)
            {
                _gridCart.CurrentCell = _gridCart.Rows[lastRow].Cells["UnitPrice"];
                _gridCart.BeginEdit(true);
            }
        }
    }

    private void AddSpecificVariantToCart(ProductDto product, ProductVariantDto variant, bool fromBarcodeScan = false)
    {
        bool isCustomerMode = !fromBarcodeScan && (_chkCustomerMode?.Checked ?? false);

        if (variant.CurrentStock <= 0)
        {
            UIHelper.ShowError($"Variant {(variant.Color ?? "")} {(variant.Size ?? "")} of '{product.Name}' is OUT OF STOCK!");
            return;
        }

        var existingVariantItem = _cart.FirstOrDefault(c => c.ProductId == product.Id && c.ProductVariantId == variant.Id);
        if (existingVariantItem != null)
        {
            if (existingVariantItem.Quantity + 1 > variant.CurrentStock)
            {
                UIHelper.ShowWarning($"Cannot add more. Reached available variant stock ({variant.CurrentStock})!");
                return;
            }
            existingVariantItem.Quantity++;
            int index = _cart.IndexOf(existingVariantItem);
            _cart.ResetItem(index);
        }
        else
        {
            var vColor = string.IsNullOrWhiteSpace(variant.Color) ? "" : variant.Color;
            var vSize = string.IsNullOrWhiteSpace(variant.Size) ? "" : variant.Size;
            var vDetails = string.Join(", ", new[] { vColor, vSize }.Where(s => !string.IsNullOrEmpty(s)));
            var displayName = string.IsNullOrEmpty(vDetails) ? product.Name : $"{product.Name} ({vDetails})";
            decimal itemPrice = product.SellingPrice + (variant.AdditionalPrice ?? 0m);
            decimal purchaseFloor = variant.PurchasePrice is > 0 ? variant.PurchasePrice.Value : product.PurchasePrice;

            _cart.Add(new CartItem
            {
                ProductId = product.Id,
                ProductVariantId = variant.Id,
                SelectedColor = variant.Color,
                SelectedSize = variant.Size,
                ProductName = displayName,
                Quantity = 1,
                BasePrice = purchaseFloor,
                UnitPrice = isCustomerMode ? null : itemPrice
            });
        }

        CalculateTotals();
        UpdateCartGrid();
    }

    private void FocusBarcodeBox()
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (!IsDisposed && Visible && _txtBarcode != null && !_txtBarcode.IsDisposed)
                _txtBarcode.Focus();
        });
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F4 || keyData == (Keys.Control | Keys.O))
        {
            OpenAddOutsourceItemDialog();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private sealed class BarcodeScannerMessageFilter : IMessageFilter
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_CHAR = 0x0102;

        private readonly BillingForm _owner;
        private readonly System.Text.StringBuilder _buffer = new();
        private long _lastTick;

        public BarcodeScannerMessageFilter(BillingForm owner)
        {
            _owner = owner;
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (_owner.IsDisposed || !_owner.Visible)
                return false;

            // Only intercept when the host window (MainForm) is the active foreground form
            var hostForm = _owner.FindForm();
            if (hostForm == null || Form.ActiveForm != hostForm)
                return false;

            // Let explicit text inputs (including _txtBarcode itself) handle their own typing
            var active = hostForm.ActiveControl;
            while (active is ContainerControl cc && cc.ActiveControl != null && cc.ActiveControl != active)
            {
                active = cc.ActiveControl;
            }

            if (active is TextBoxBase || active is ComboBox || active is NumericUpDown || active is DataGridViewTextBoxEditingControl)
            {
                _buffer.Clear();
                return false;
            }

            long now = Environment.TickCount64;

            if (m.Msg == WM_CHAR)
            {
                char ch = (char)m.WParam.ToInt32();
                if (ch >= ' ' && !char.IsControl(ch))
                {
                    if (now - _lastTick > 120)
                        _buffer.Clear();

                    _buffer.Append(ch);
                    _lastTick = now;
                    return true;
                }
            }
            else if (m.Msg == WM_KEYDOWN)
            {
                var key = (Keys)(m.WParam.ToInt32() & 0xFFFF);
                if (key == Keys.Enter || key == Keys.Tab)
                {
                    if (_buffer.Length >= 3 && (now - _lastTick) < 300)
                    {
                        string scanned = _buffer.ToString();
                        _buffer.Clear();
                        _owner.BeginInvoke(async () =>
                        {
                            await _owner.ProcessBarcodeAsync(scanned);
                            _owner.FocusBarcodeBox();
                        });
                        return true;
                    }
                    _buffer.Clear();
                }
            }

            return false;
        }
    }

    private async Task ProcessBarcodeAsync(string barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode)) return;

        var clean = barcode.Trim();

        // 1. Check if matches a specific variant barcode/SKU in loaded catalog
        foreach (var p in _allProducts)
        {
            var vMatch = p.Variants?.FirstOrDefault(v => v.IsActive && string.Equals(v.Sku, clean, StringComparison.OrdinalIgnoreCase));
            if (vMatch != null)
            {
                AddSpecificVariantToCart(p, vMatch, fromBarcodeScan: true);
                return;
            }
        }

        // 2. Check if matches main product barcode in loaded catalog
        var product = _allProducts.FirstOrDefault(p => string.Equals(p.Barcode, clean, StringComparison.OrdinalIgnoreCase));
        if (product != null)
        {
            AddToCart(product, fromBarcodeScan: true);
            return;
        }

        // 3. Fallback: query database directly (handles newly added products not yet refreshed in cache)
        var dbProduct = await _productService.GetByBarcodeAsync(clean);
        if (dbProduct != null)
        {
            _allProducts.Add(dbProduct);
            RebuildProductIndex();
            var vMatch = dbProduct.Variants?.FirstOrDefault(v => v.IsActive && string.Equals(v.Sku, clean, StringComparison.OrdinalIgnoreCase));
            if (vMatch != null)
                AddSpecificVariantToCart(dbProduct, vMatch, fromBarcodeScan: true);
            else
                AddToCart(dbProduct, fromBarcodeScan: true);
            return;
        }

        UIHelper.ShowWarning($"No product or variant found with barcode: '{barcode}'.");
    }

    private void UpdateCartGrid()
    {
        int totalUnits = _cart.Sum(c => c.Quantity);
        int totalItems = _cart.Count;
        if (_lblCartCountBadge != null)
        {
            _lblCartCountBadge.Text = totalItems == 0
                ? "0 items"
                : $"{totalItems} {(totalItems == 1 ? "Item" : "Items")} ({totalUnits} pcs)";
            _lblCartCountBadge.BackColor = AppTheme.IsDarkMode
                ? (totalItems > 0 ? Color.FromArgb(36, 52, 82) : AppTheme.BackgroundCard)
                : (totalItems > 0 ? Color.FromArgb(224, 242, 254) : Color.FromArgb(241, 245, 249));
            _lblCartCountBadge.ForeColor = totalItems > 0 ? AppTheme.AccentPrimary : AppTheme.TextSecondary;
        }

        // Update product catalogue cards with active in-cart quantities
        if (_pnlProducts != null)
        {
            foreach (Control ctrl in _pnlProducts.Controls)
            {
                if (ctrl is ProductTileControl tile)
                {
                    int inCartQty = _cart.Where(c => c.ProductId == tile.ProductId).Sum(c => c.Quantity);
                    tile.UpdateCartQuantity(inCartQty);
                }
            }
        }

        if (_gridCart.DataSource == null)
        {
            _gridCart.DataSource = _cart;

            if (_gridCart.Columns["ProductId"] != null) _gridCart.Columns["ProductId"].Visible = false;
            if (_gridCart.Columns["ProductVariantId"] != null) _gridCart.Columns["ProductVariantId"].Visible = false;
            if (_gridCart.Columns["SelectedSize"] != null) _gridCart.Columns["SelectedSize"].Visible = false;
            if (_gridCart.Columns["SelectedColor"] != null) _gridCart.Columns["SelectedColor"].Visible = false;
            if (_gridCart.Columns["BasePrice"] != null) _gridCart.Columns["BasePrice"].Visible = false;
            if (_gridCart.Columns["UnitPrice"] != null) _gridCart.Columns["UnitPrice"].Visible = false;
            if (_gridCart.Columns["CustomPriceDisplay"] != null) _gridCart.Columns["CustomPriceDisplay"].Visible = false;
            if (_gridCart.Columns["VariantBreakdown"] != null) _gridCart.Columns["VariantBreakdown"].Visible = false;
            if (_gridCart.Columns["IsOutsourced"] != null) _gridCart.Columns["IsOutsourced"].Visible = false;
            if (_gridCart.Columns["OutsourceItemName"] != null) _gridCart.Columns["OutsourceItemName"].Visible = false;
            if (_gridCart.Columns["OutsourceSupplier"] != null) _gridCart.Columns["OutsourceSupplier"].Visible = false;
            if (_gridCart.Columns["UnitCost"] != null) _gridCart.Columns["UnitCost"].Visible = false;
            if (_gridCart.Columns["IsCostSettled"] != null) _gridCart.Columns["IsCostSettled"].Visible = false;

            if (_gridCart.Columns["ProductName"] != null)
            {
                _gridCart.Columns["ProductName"].ReadOnly = true;
                _gridCart.Columns["ProductName"].HeaderText = "Item";
                _gridCart.Columns["ProductName"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }

            if (_gridCart.Columns["Price"] != null)
            {
                _gridCart.Columns["Price"].ReadOnly = false;
                _gridCart.Columns["Price"].HeaderText = "Price";
                _gridCart.Columns["Price"].Width = 75;
                _gridCart.Columns["Price"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                _gridCart.Columns["Price"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            if (_gridCart.Columns["MinusBtn"] == null)
            {
                _gridCart.Columns.Add(new DataGridViewButtonColumn { Name = "MinusBtn", HeaderText = "", Text = "-", UseColumnTextForButtonValue = true, Width = 26, FlatStyle = FlatStyle.Flat });
                _gridCart.Columns["MinusBtn"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            if (_gridCart.Columns["Quantity"] != null)
            {
                _gridCart.Columns["Quantity"].ReadOnly = false;
                _gridCart.Columns["Quantity"].HeaderText = "Qty";
                _gridCart.Columns["Quantity"].Width = 44;
                _gridCart.Columns["Quantity"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                _gridCart.Columns["Quantity"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            if (_gridCart.Columns["PlusBtn"] == null)
            {
                _gridCart.Columns.Add(new DataGridViewButtonColumn { Name = "PlusBtn", HeaderText = "", Text = "+", UseColumnTextForButtonValue = true, Width = 26, FlatStyle = FlatStyle.Flat });
                _gridCart.Columns["PlusBtn"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            if (_gridCart.Columns["Total"] != null)
            {
                _gridCart.Columns["Total"].ReadOnly = true;
                _gridCart.Columns["Total"].HeaderText = "Total";
                _gridCart.Columns["Total"].DefaultCellStyle.Format = "N0";
                _gridCart.Columns["Total"].Width = 75;
                _gridCart.Columns["Total"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                _gridCart.Columns["Total"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            if (_gridCart.Columns["RemoveBtn"] == null)
            {
                _gridCart.Columns.Add(new DataGridViewButtonColumn { Name = "RemoveBtn", HeaderText = "", Text = "✕", UseColumnTextForButtonValue = true, Width = 28, FlatStyle = FlatStyle.Flat });
                _gridCart.Columns["RemoveBtn"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }

            // Reorder columns cleanly
            _gridCart.Columns["ProductName"].DisplayIndex = 0;
            if (_gridCart.Columns["Price"] != null) _gridCart.Columns["Price"].DisplayIndex = 1;
            _gridCart.Columns["MinusBtn"].DisplayIndex = 2;
            _gridCart.Columns["Quantity"].DisplayIndex = 3;
            _gridCart.Columns["PlusBtn"].DisplayIndex = 4;
            _gridCart.Columns["Total"].DisplayIndex = 5;
            _gridCart.Columns["RemoveBtn"].DisplayIndex = 6;
        }

        CalculateTotals();
    }

    private void GridCart_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || _isInitializing || e.RowIndex >= _cart.Count) return;

        string colName = _gridCart.Columns[e.ColumnIndex].Name;

        if (colName == "Quantity")
        {
            var cartItem = _cart[e.RowIndex];
            if (cartItem.Quantity <= 0)
            {
                _cart.RemoveAt(e.RowIndex);
                BeginInvoke(new Action(UpdateCartGrid));
            }
            else
            {
                _gridCart.InvalidateRow(e.RowIndex);
                BeginInvoke(new Action(CalculateTotals));
            }
        }
        else if (colName == "Price" || colName == "UnitPrice")
        {
            var cartItem = _cart[e.RowIndex];
            if (cartItem.UnitPrice.HasValue)
            {
                // Silently auto-replace if entered price is lower than product base selling price (unless outsourced)
                if (!cartItem.IsOutsourced && cartItem.UnitPrice.Value < cartItem.BasePrice)
                {
                    cartItem.UnitPrice = cartItem.BasePrice;
                    cartItem.CustomPriceDisplay = null;
                    _cart.ResetItem(e.RowIndex);
                }
                else
                {
                    _gridCart.InvalidateRow(e.RowIndex);
                }
            }

            BeginInvoke(new Action(CalculateTotals));
            BeginInvoke(new Action(UpdateCartGrid));
        }
    }

    private void GridCart_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.RowIndex >= _cart.Count) return;

        string colName = _gridCart.Columns[e.ColumnIndex].Name;
        if (colName == "Price" || colName == "UnitPrice")
        {
            var cartItem = _cart[e.RowIndex];
            // If left empty or less than base price, silently auto-replace with base product price (unless outsourced)
            if (!cartItem.UnitPrice.HasValue || (!cartItem.IsOutsourced && cartItem.UnitPrice.Value < cartItem.BasePrice))
            {
                cartItem.UnitPrice = cartItem.BasePrice;
                cartItem.CustomPriceDisplay = null;
                _cart.ResetItem(e.RowIndex);
                BeginInvoke(new Action(CalculateTotals));
                BeginInvoke(new Action(UpdateCartGrid));
            }
        }
    }

    private void GridCart_CellClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

        string colName = _gridCart.Columns[e.ColumnIndex].Name;
        var cartItem = _cart[e.RowIndex];

        if (colName == "RemoveBtn")
        {
            _cart.RemoveAt(e.RowIndex);
            BeginInvoke(new Action(CalculateTotals));
            BeginInvoke(new Action(UpdateCartGrid));
        }
        else if (colName == "MinusBtn")
        {
            var product = _allProducts.FirstOrDefault(p => p.Id == cartItem.ProductId);
            var activeVariants = product?.Variants?.Where(v => v.IsActive).ToList();

            if (product != null && activeVariants != null && activeVariants.Count > 0)
            {
                var existingBreakdown = cartItem.VariantBreakdown ??
                    (cartItem.ProductVariantId.HasValue
                        ? new List<VariantBreakdownDto> { new(cartItem.ProductVariantId.Value, cartItem.Quantity, cartItem.UnitPrice ?? cartItem.BasePrice, cartItem.SelectedSize, cartItem.SelectedColor) }
                        : null);

                using var dlg = new VariantSelectionDialog(product, existingBreakdown);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    ApplyVariantSelectionToCartItem(cartItem, product, dlg, e.RowIndex);
                }
            }
            else
            {
                cartItem.Quantity--;
                if (cartItem.Quantity <= 0)
                    _cart.RemoveAt(e.RowIndex);
                else
                    _cart.ResetItem(e.RowIndex);

                BeginInvoke(new Action(CalculateTotals));
                BeginInvoke(new Action(UpdateCartGrid));
            }
        }
        else if (colName == "PlusBtn")
        {
            var product = _allProducts.FirstOrDefault(p => p.Id == cartItem.ProductId);
            var activeVariants = product?.Variants?.Where(v => v.IsActive).ToList();

            if (product != null && activeVariants != null && activeVariants.Count > 0)
            {
                var existingBreakdown = cartItem.VariantBreakdown ??
                    (cartItem.ProductVariantId.HasValue
                        ? new List<VariantBreakdownDto> { new(cartItem.ProductVariantId.Value, cartItem.Quantity, cartItem.UnitPrice ?? cartItem.BasePrice, cartItem.SelectedSize, cartItem.SelectedColor) }
                        : null);

                using var dlg = new VariantSelectionDialog(product, existingBreakdown);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    ApplyVariantSelectionToCartItem(cartItem, product, dlg, e.RowIndex);
                }
            }
            else
            {
                cartItem.Quantity++;
                _cart.ResetItem(e.RowIndex);
                BeginInvoke(new Action(CalculateTotals));
                BeginInvoke(new Action(UpdateCartGrid));
            }
        }
    }

    private void GridCart_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.RowIndex >= _cart.Count) return;

        var cartItem = _cart[e.RowIndex];
        var product = _allProducts.FirstOrDefault(p => p.Id == cartItem.ProductId);
        var activeVariants = product?.Variants?.Where(v => v.IsActive).ToList();

        if (product != null && activeVariants != null && activeVariants.Count > 0)
        {
            var existingBreakdown = cartItem.VariantBreakdown ??
                (cartItem.ProductVariantId.HasValue
                    ? new List<VariantBreakdownDto> { new(cartItem.ProductVariantId.Value, cartItem.Quantity, cartItem.UnitPrice ?? cartItem.BasePrice, cartItem.SelectedSize, cartItem.SelectedColor) }
                    : null);

            using var dlg = new VariantSelectionDialog(product, existingBreakdown);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                ApplyVariantSelectionToCartItem(cartItem, product, dlg, e.RowIndex);
            }
        }
    }

    private void ApplyVariantSelectionToCartItem(CartItem cartItem, ProductDto product, VariantSelectionDialog dlg, int rowIndex)
    {
        if (dlg.SelectedItems.Count == 0)
        {
            _cart.RemoveAt(rowIndex);
            CalculateTotals();
            UpdateCartGrid();
            return;
        }

        var breakdownList = new List<VariantBreakdownDto>();
        var variantParts = new List<string>();
        int totalQty = 0;
        decimal totalAmount = 0m;
        decimal baseAmount = 0m;

        foreach (var item in dlg.SelectedItems)
        {
            int qty = item.Quantity;
            if (qty <= 0) continue;

            decimal itemBasePrice = item.BasePrice;
            decimal itemEffectivePrice = item.CustomPrice >= itemBasePrice ? item.CustomPrice : itemBasePrice;

            totalQty += qty;
            totalAmount += itemEffectivePrice * qty;
            baseAmount += itemBasePrice * qty;

            breakdownList.Add(new VariantBreakdownDto(
                item.Variant.Id,
                qty,
                itemEffectivePrice,
                item.Variant.Size,
                item.Variant.Color
            ));

            variantParts.Add(FormatVariantPart(product, item.Variant, qty));
        }

        string variantSummary = string.Join(", ", variantParts);
        string displayName = $"{product.Name} ({variantSummary})";

        decimal unitPrice = totalQty > 0 ? (totalAmount / totalQty) : 0m;
        decimal basePrice = totalQty > 0 ? (baseAmount / totalQty) : 0m;

        var distinctPrices = breakdownList.Select(b => b.UnitPrice).Distinct().ToList();
        string priceSummary = string.Join(", ", distinctPrices.Select(p => p % 1 == 0 ? p.ToString("0") : p.ToString("0.##")));

        cartItem.ProductVariantId = dlg.SelectedItems.Count == 1 ? dlg.SelectedItems[0].Variant.Id : null;
        cartItem.SelectedColor = dlg.SelectedItems.Count == 1 ? dlg.SelectedItems[0].Variant.Color : $"PRICES:{priceSummary}";
        cartItem.SelectedSize = variantSummary;
        cartItem.ProductName = displayName;
        cartItem.Quantity = totalQty;
        cartItem.BasePrice = basePrice;
        cartItem.UnitPrice = unitPrice;
        cartItem.CustomPriceDisplay = priceSummary;
        cartItem.VariantBreakdown = breakdownList;

        _cart.ResetItem(rowIndex);
        CalculateTotals();
        UpdateCartGrid();
    }

    private void CalculateTotals()
    {
        if (_isInitializing) return;

        decimal subTotal = _cart.Sum(c => c.Total);
        _lblSubTotal.Text = $"PKR {subTotal:N0}";

        int totalUnits = _cart.Sum(c => c.Quantity);
        if (_lblSubTotalTitle != null)
        {
            _lblSubTotalTitle.Text = totalUnits > 0 ? $"SubTotal ({totalUnits} pcs)" : "SubTotal";
        }

        decimal.TryParse(_txtDiscount.Text, out decimal discAmt);
        decimal.TryParse(_txtReturnAmount.Text, out decimal returnAmt);
        decimal.TryParse(_txtTax.Text, out decimal taxPct);
        decimal.TryParse(_txtPendingAmount.Text, out decimal pendingAmt);
        decimal taxAmt = subTotal * (taxPct / 100);
        decimal total = Math.Round(subTotal - discAmt - returnAmt + taxAmt + pendingAmt, 0, MidpointRounding.AwayFromZero);

        _lblTotal.Text = $"PKR {total:N0}";

        decimal paid = 0m;
        if (_selectedPayment == PaymentMethod.Split)
        {
            decimal.TryParse(_txtSplitCash.Text, out decimal sc);
            decimal.TryParse(_txtSplitOnline.Text, out decimal so);
            paid = Math.Max(0, sc) + Math.Max(0, so);
        }
        else
        {
            decimal.TryParse(_txtPaidAmount.Text, out paid);
        }
        decimal change = paid - total;
        if (paid <= 0)
        {
            _lblChange.Text = "PKR 0";
            _lblChange.ForeColor = AppTheme.TextSecondary;
        }
        else
        {
            _lblChange.Text = change >= 0 ? $"PKR {change:N0}" : $"Due: PKR {Math.Abs(change):N0}";
            _lblChange.ForeColor = change >= 0 ? AppTheme.AccentSuccess : AppTheme.AccentDanger;
        }
    }

    private decimal GetCurrentBillTotal()
    {
        decimal subTotal = _cart.Sum(c => c.Total);
        decimal.TryParse(_txtDiscount.Text, out decimal discAmt);
        decimal.TryParse(_txtReturnAmount.Text, out decimal returnAmt);
        decimal.TryParse(_txtTax.Text, out decimal taxPct);
        decimal.TryParse(_txtPendingAmount.Text, out decimal pendingAmt);
        decimal taxAmt = subTotal * (taxPct / 100);
        return Math.Round(subTotal - discAmt - returnAmt + taxAmt + pendingAmt, 0, MidpointRounding.AwayFromZero);
    }

    private void OnSplitCashChanged()
    {
        if (_isUpdatingSplit || _selectedPayment != PaymentMethod.Split) return;
        _isUpdatingSplit = true;
        try
        {
            decimal total = GetCurrentBillTotal();
            if (decimal.TryParse(_txtSplitCash.Text.Trim(), out decimal cash) && cash >= 0)
            {
                decimal remainingOnline = Math.Max(0, total - cash);
                _txtSplitOnline.Text = remainingOnline.ToString("0.##");
            }
        }
        finally
        {
            _isUpdatingSplit = false;
        }
        CalculateTotals();
    }

    private void OnSplitOnlineChanged()
    {
        if (_isUpdatingSplit || _selectedPayment != PaymentMethod.Split) return;
        CalculateTotals();
    }

    private void SelectPayment(PaymentMethod method)
    {
        _selectedPayment = method;
        AppTheme.StyleSecondaryButton(_btnCash);
        _btnCash.Text = "💵 Cash";
        AppTheme.StyleSecondaryButton(_btnCard);
        _btnCard.Text = "💳 Online";
        AppTheme.StyleSecondaryButton(_btnSplit);
        _btnSplit.Text = "🔀 Split";
        AppTheme.StyleSecondaryButton(_btnPayLater);
        _btnPayLater.Text = "⏳ Pay Later";

        _pnlPaidSplit.Visible = method == PaymentMethod.Split;
        _pnlPaidSingle.Visible = method != PaymentMethod.Split;

        if (method == PaymentMethod.Cash)
        {
            AppTheme.StylePrimaryButton(_btnCash);
            _btnCash.Text = "✓ 💵 Cash";
        }
        else if (method == PaymentMethod.Card)
        {
            AppTheme.StylePrimaryButton(_btnCard);
            string channelLabel = GetOnlineChannelLabel();
            _btnCard.Text = $"✓ 💳 {channelLabel}";
        }
        else if (method == PaymentMethod.Split)
        {
            AppTheme.StylePrimaryButton(_btnSplit);
            _btnSplit.Text = "✓ 🔀 Split";
            decimal total = GetCurrentBillTotal();
            _isUpdatingSplit = true;
            _txtSplitCash.Text = "0";
            _txtSplitOnline.Text = total.ToString("0.##");
            _isUpdatingSplit = false;
            _txtSplitCash.Focus();
            _txtSplitCash.SelectAll();
        }
        else if (method == PaymentMethod.PayLater)
        {
            AppTheme.StyleCustomColorButton(_btnPayLater, AppTheme.AccentWarning);
            _btnPayLater.Text = "✓ ⏳ Pay Later";
            _txtPaidAmount.Text = "0";
        }

        CalculateTotals();
    }

    private string GetOnlineChannelLabel() => _selectedOnlineChannel switch
    {
        OnlinePaymentChannel.EasyPaisa => "EasyPaisa",
        OnlinePaymentChannel.JazzCash => "JazzCash",
        OnlinePaymentChannel.Bank => "Bank",
        OnlinePaymentChannel.Card => "Card",
        OnlinePaymentChannel.Other => "Other",
        _ => "Online"
    };

    private async Task CompleteOrderAsync()
    {
        if (!_cart.Any())
        {
            UIHelper.ShowWarning("Cart is empty.");
            return;
        }

        // Ensure any blank unit prices are populated with BasePrice
        foreach (var item in _cart)
        {
            if (!item.UnitPrice.HasValue || item.UnitPrice.Value < item.BasePrice)
            {
                item.UnitPrice = item.BasePrice;
            }
        }
        CalculateTotals();
        UpdateCartGrid();

        decimal.TryParse(_txtDiscount.Text, out decimal discAmt);
        decimal.TryParse(_txtReturnAmount.Text, out decimal returnAmt);
        decimal.TryParse(_txtPendingAmount.Text, out decimal pendingAmt);
        if (!decimal.TryParse(_txtTax.Text, out decimal taxPct) || taxPct < 0 || taxPct > 100)
        {
            UIHelper.ShowError("Sale Tax must be between 0 and 100.");
            return;
        }

        decimal subTotal = _cart.Sum(c => c.Total);
        decimal taxAmt = subTotal * (taxPct / 100);
        decimal total = Math.Round(subTotal - discAmt - returnAmt + taxAmt + pendingAmt, 0, MidpointRounding.AwayFromZero);

        if (total <= 0)
        {
            UIHelper.ShowError("Negative or zero amount can't be billed. Please check the discount or return amount.");
            return;
        }

        string? customerName = null;
        string? customerPhone = null;
        decimal paid = 0;
        decimal splitCash = 0m;
        decimal splitOnline = 0m;

        if (_selectedPayment == PaymentMethod.Split)
        {
            if (!decimal.TryParse(_txtSplitCash.Text.Trim(), out splitCash) || splitCash < 0 ||
                !decimal.TryParse(_txtSplitOnline.Text.Trim(), out splitOnline) || splitOnline < 0)
            {
                UIHelper.ShowWarning("Please enter valid non-negative Cash and Online amounts.");
                return;
            }
            paid = splitCash + splitOnline;
            if (paid < total)
            {
                UIHelper.ShowWarning($"Split total (PKR {paid:N0}) is less than bill total (PKR {total:N0}).\nPlease cover the full amount or use Pay Later.");
                return;
            }
        }

        if (_selectedPayment == PaymentMethod.PayLater)
        {
            using var infoForm = new CustomerInfoForm(total);
            if (infoForm.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            customerName = infoForm.CustomerName;
            customerPhone = infoForm.CustomerPhone;
            paid = infoForm.InitialPaidAmount;
            _txtPaidAmount.Text = paid.ToString("0.##");
        }
        else
        {
            var confirm = MessageBox.Show(
                "Are you sure you want to complete this order?",
                "Confirm Order",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm == DialogResult.No)
            {
                return;
            }

            // Customer details prompt dialog (Optional with Skip)
            using var custDialog = new CustomerPromptDialog(total);
            if (custDialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            if (!custDialog.IsSkipped)
            {
                customerName = custDialog.CustomerName;
                customerPhone = custDialog.CustomerPhone;
            }

            if (_selectedPayment != PaymentMethod.Split)
            {
                decimal.TryParse(_txtPaidAmount.Text, out paid);
                if (paid <= 0)
                {
                    paid = total;
                }
            }
        }

        int? salesmanId = null;
        if (_cmbSalesman.SelectedValue is int sId && sId > 0)
            salesmanId = sId;

        string saleNotes = _selectedPayment switch
        {
            PaymentMethod.Card => $"[Channel:{_selectedOnlineChannel}]",
            PaymentMethod.Split => $"[Split: Cash {splitCash:N0} + {GetOnlineChannelLabel()} {splitOnline:N0}]",
            _ => ""
        };

        var dto = new CreateSaleDto(
            CustomerId: null,
            CustomerName: customerName,
            CustomerPhone: customerPhone,
            UserId: SessionManager.CurrentUserId ?? 1,
            SalesmanId: salesmanId,
            Items: _cart.Select(c => new CreateSaleItemDto(
                c.IsOutsourced ? null : c.ProductId,
                c.Quantity,
                c.UnitPrice ?? c.BasePrice,
                0,
                c.ProductVariantId,
                c.SelectedSize,
                c.SelectedColor,
                c.VariantBreakdown,
                c.IsOutsourced,
                c.OutsourceItemName,
                c.OutsourceSupplier,
                c.UnitCost,
                c.IsCostSettled
            )).ToList(),
            DiscountAmount: discAmt,
            TaxPercent: taxPct,
            PaidAmount: paid,
            PaymentMethod: _selectedPayment,
            OrderType: _selectedOrderType,
            Notes: saleNotes,
            HasReceipt: true,
            ReturnAmount: returnAmt,
            PreviousPendingAmount: pendingAmt,
            CashPaidAmount: splitCash,
            OnlinePaidAmount: splitOnline,
            OnlinePaymentChannel: _selectedPayment == PaymentMethod.Split ? GetOnlineChannelLabel() : null
        );

        try
        {
            _btnComplete.Enabled = false;
            var sale = await _saleService.CreateSaleAsync(dto);

            var settings = _serviceProvider.GetRequiredService<POSBilling.Data.Context.POSBillingDbContext>().Settings.ToDictionary(s => s.Key, s => s.Value);
            var receiptConfig = POSBilling.Business.DTOs.ReceiptCustomizationDto.FromDictionary(settings);

            using (var actionForm = new ReceiptActionForm(sale.InvoiceNumber, sale.TotalAmount, receiptConfig.PrintCopies))
            {
                actionForm.ShowDialog(this);
                var choice = actionForm.SelectedAction;

                if (choice != ReceiptAction.Skip)
                {
                    var printer = new POSBilling.Desktop.Helpers.ReceiptPrinter(
                        sale,
                        settings.GetValueOrDefault("BusinessName", "Walk & Wear Mall") ?? "Walk & Wear Mall",
                        settings.GetValueOrDefault("BusinessPhone", "") ?? "",
                        settings.GetValueOrDefault("BusinessAddress", "") ?? "",
                        receiptConfig.HeaderNote,
                        receiptConfig.FooterNote,
                        settings.GetValueOrDefault("Currency", "PKR") ?? "PKR",
                        settings.GetValueOrDefault("BusinessLogo", "") ?? "",
                        receiptConfig
                    );

                    if (choice == ReceiptAction.Print)
                    {
                        int copies = actionForm.SelectedCopies;

                        int printMode = 3;
                        if (int.TryParse(settings.GetValueOrDefault("PrintMode", "3"), out int m) && m >= 1 && m <= 3)
                            printMode = m;

                        string? cashierPrinter = settings.GetValueOrDefault("CashierPrinter", null);
                        string? kitchenPrinter = settings.GetValueOrDefault("KitchenPrinter", null);

                        if (printMode == 1) // Two Printers
                        {
                            printer.IsKitchenReceipt = false;
                            printer.Print(preview: false, printerName: cashierPrinter);

                            if (copies >= 2)
                            {
                                printer.IsKitchenReceipt = true;
                                printer.Print(preview: false, printerName: kitchenPrinter);
                            }
                        }
                        else if (printMode == 2) // Single Printer Direct
                        {
                            printer.IsKitchenReceipt = false;
                            printer.Print(preview: false, printerName: cashierPrinter);

                            if (copies >= 2)
                            {
                                printer.IsKitchenReceipt = true;
                                printer.Print(preview: false, printerName: cashierPrinter);
                            }
                            if (copies >= 3)
                            {
                                printer.IsKitchenReceipt = false;
                                printer.Print(preview: false, printerName: cashierPrinter);
                            }
                        }
                        else // Single Printer (Show Preview)
                        {
                            printer.IsKitchenReceipt = false;
                            printer.Print(preview: true, printerName: cashierPrinter);

                            if (copies >= 2)
                            {
                                printer.IsKitchenReceipt = true;
                                printer.Print(preview: true, printerName: cashierPrinter);
                            }
                            if (copies >= 3)
                            {
                                printer.IsKitchenReceipt = false;
                                printer.Print(preview: true, printerName: cashierPrinter);
                            }
                        }
                    }
                    else if (choice == ReceiptAction.Download)
                    {
                        printer.SaveWithDialog();
                    }
                }
            }

            await ResetAfterOrderCompleteAsync();
        }
        catch (Exception ex)
        {
            _btnComplete.Enabled = true;
            string msg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            UIHelper.ShowError($"Failed to complete order:\n{msg}");
        }
        finally
        {
            _btnComplete.Enabled = true;
        }
    }

    private async Task ResetAfterOrderCompleteAsync()
    {
        _cart.Clear();
        _txtDiscount.Text = "0";
        _txtReturnAmount.Text = "0";
        _txtPendingAmount.Text = "0";
        _txtPaidAmount.Text = "0";
        _isUpdatingSplit = true;
        _txtSplitCash.Text = "0";
        _txtSplitOnline.Text = "0";
        _isUpdatingSplit = false;
        _txtSearch.Clear();
        if (_cmbSalesman.Items.Count > 0) _cmbSalesman.SelectedIndex = 0;
        SelectPayment(PaymentMethod.Cash);

        try
        {
            var settingService = _serviceProvider.GetRequiredService<ISettingService>();
            var settingsList = await settingService.GetAllAsync();
            var settings = settingsList.ToDictionary(s => s.Key, s => s.Value);
            _txtTax.Text = settings.GetValueOrDefault("TaxPercent", "0");
        }
        catch
        {
            _txtTax.Text = "0";
        }

        try
        {
            _allProducts = (await _productService.GetAllAsync()).ToList();
            RebuildProductIndex();
            FilterProducts();
        }
        catch { }

        UpdateCartGrid();
        FocusBarcodeBox();
    }

    private void RebuildProductIndex()
    {
        _indexedProducts = _allProducts
            .Select(p => (Product: p, LowerName: p.Name.ToLowerInvariant(), CategoryId: p.CategoryId))
            .ToArray();
    }

    private static string FormatVariantPart(ProductDto product, ProductVariantDto variant, int quantity)
    {
        var color = variant.Color?.Trim();
        if (color == "—") color = null;

        var size = variant.Size?.Trim();
        if (size == "—") size = null;

        string unitSuffix = "";
        if (!string.IsNullOrWhiteSpace(product.Unit) && !string.Equals(product.Unit, "Pcs", StringComparison.OrdinalIgnoreCase))
        {
            unitSuffix = product.Unit.ToLowerInvariant();
        }

        string sizeLabel = "";
        if (!string.IsNullOrWhiteSpace(size))
        {
            if (!string.IsNullOrEmpty(unitSuffix) && !size.ToLowerInvariant().Contains(unitSuffix))
            {
                sizeLabel = $"{size}{unitSuffix}";
            }
            else
            {
                sizeLabel = size;
            }
        }

        string label;
        if (!string.IsNullOrEmpty(color) && !string.IsNullOrEmpty(sizeLabel))
            label = $"{color} {sizeLabel}";
        else if (!string.IsNullOrEmpty(sizeLabel))
            label = sizeLabel;
        else if (!string.IsNullOrEmpty(color))
            label = color;
        else
            label = "Item";

        return $"{quantity}x {label}";
    }

    private void OpenAddOutsourceItemDialog()
    {
        using var dlg = new AddOutsourceItemDialog();
        if (dlg.ShowDialog() == DialogResult.OK && dlg.Result != null)
        {
            var res = dlg.Result;
            _cart.Add(new CartItem
            {
                ProductId = 0,
                ProductName = $"[Outsource] {res.ItemName}",
                BasePrice = res.SellingPrice,
                UnitPrice = res.SellingPrice,
                Quantity = res.Quantity,
                IsOutsourced = true,
                OutsourceItemName = res.ItemName,
                OutsourceSupplier = res.SupplierName,
                UnitCost = res.UnitCost,
                IsCostSettled = res.IsCostSettled
            });

            UpdateCartGrid();
            CalculateTotals();
        }
    }

    private class CartItem
    {
        public int ProductId { get; set; }
        public int? ProductVariantId { get; set; }
        public string? SelectedSize { get; set; }
        public string? SelectedColor { get; set; }
        public string ProductName { get; set; } = "";
        public decimal BasePrice { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? CustomPriceDisplay { get; set; }

        public bool IsOutsourced { get; set; } = false;
        public string? OutsourceItemName { get; set; }
        public string? OutsourceSupplier { get; set; }
        public decimal UnitCost { get; set; } = 0;
        public bool IsCostSettled { get; set; } = false;

        public string Price
        {
            get => !string.IsNullOrWhiteSpace(CustomPriceDisplay)
                ? CustomPriceDisplay
                : (UnitPrice.HasValue ? (UnitPrice.Value % 1 == 0 ? UnitPrice.Value.ToString("0") : UnitPrice.Value.ToString("0.##")) : "");
            set
            {
                if (decimal.TryParse(value, out var p))
                {
                    UnitPrice = p;
                    CustomPriceDisplay = null;
                }
            }
        }

        public int Quantity { get; set; }
        public decimal Total => Quantity * (UnitPrice ?? 0m);
        public List<VariantBreakdownDto>? VariantBreakdown { get; set; }
    }
}
