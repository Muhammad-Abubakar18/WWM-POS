using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Business.Services;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Products;

public sealed class ImportProductsDialog : Form
{
    private readonly IProductService _productService;
    private readonly ISettingService? _settingService;
    private readonly List<CategoryDto> _categories;
    private readonly int? _currentUserId;

    private TextBox _txtFilePath = null!;
    private TextBox _txtSearch = null!;
    private ComboBox _cmbWorksheet = null!;
    private NumericUpDown _numTransport = null!;
    private NumericUpDown _numProfit = null!;
    private CheckBox _chkAutoCalcSale = null!;
    private CheckBox _chkEnableUrduOcr = null!;
    private ComboBox _cmbDuplicateMode = null!;
    private CheckBox _chkCreateCategories = null!;
    private ComboBox _cmbFallbackCategory = null!;
    private Label _lblFormulaBanner = null!;
    private Label _lblQuotaBadge = null!;
    private Label _lblSummary = null!;
    private DataGridView _gridPreview = null!;
    private Button _btnImport = null!;
    private Button _btnScanImage = null!;

    // Split-screen Bill Image Viewer controls
    private SplitContainer _splitWorkspace = null!;
    private Panel _pnlImageScroll = null!;
    private PictureBox _picBill = null!;
    private Label _lblImageZoom = null!;
    private Image? _loadedBillImage;
    private float _zoomFactor = 1.0f;
    private string _lastRawOcrText = string.Empty;

    private List<ExcelProductImportRow> _rows = new();
    private readonly HashSet<ExcelProductImportRow> _includedRows = new();
    private bool _isUpdatingGrid;
    private bool _isSwitchingSheet;

    public ImportProductsDialog(
        IProductService productService,
        List<CategoryDto> categories,
        int? currentUserId = null,
        ISettingService? settingService = null)
    {
        _productService = productService;
        _settingService = settingService;
        _categories = categories;
        _currentUserId = currentUserId;

        InitializeComponent();
        UpdateFormulaBanner();
        Load += async (_, __) => await RefreshQuotaBadgeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _loadedBillImage?.Dispose();
            _loadedBillImage = null;
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Import Products (Excel / CSV / Bill Image)";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1280, 800);
        MinimumSize = new Size(1060, 660);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        FormBorderStyle = FormBorderStyle.Sizable;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(14),
            BackColor = AppTheme.BackgroundDark
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));  // 0: Header
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 1: File / Bill Image picker bar
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118F)); // 2: Transport & Profit controls
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));  // 3: Formula banner
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));  // 4: Search & row actions bar
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // 5: Split preview grid + bill viewer
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 6: Footer actions

        // 0. Header
        var pnlHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 4)
        };
        pnlHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260F));
        pnlHeader.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        pnlHeader.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));

        var lblTitle = new Label
        {
            Text = "📥 Bulk Import Products — Excel / CSV / Handwritten Bill Image",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _lblQuotaBadge = new Label
        {
            Text = "📊 Bills Left Today: —",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.NavyPrimary,
            BackColor = Color.FromArgb(240, 253, 244),
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(8, 2, 0, 2)
        };
        var lblSub = new Label
        {
            Text = "Upload an Excel/CSV sheet or scan a printed/handwritten English & Urdu bill photo, review/edit any row, apply Transport & Profit, and import.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        pnlHeader.Controls.Add(lblTitle, 0, 0);
        pnlHeader.Controls.Add(_lblQuotaBadge, 1, 0);
        pnlHeader.SetRowSpan(_lblQuotaBadge, 2);
        pnlHeader.Controls.Add(lblSub, 0, 1);

        // 1. File, Bill Image & Sheet Picker Bar
        var pnlFile = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(8, 6, 8, 6),
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165F)); // Browse Excel
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175F)); // Scan Bill Image
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));  // File path
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 68F));  // Sheet label
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155F)); // Sheet dropdown
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165F)); // Sample template

        var btnBrowse = new Button { Text = "📂 Browse Excel", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 6, 2) };
        AppTheme.StylePrimaryButton(btnBrowse);
        btnBrowse.Click += (s, e) => BrowseAndLoadFile();

        _btnScanImage = new Button { Text = "📷 Scan Bill Image", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 2) };
        AppTheme.StyleSecondaryButton(_btnScanImage);
        _btnScanImage.ForeColor = AppTheme.NavyPrimary;
        _btnScanImage.Font = AppTheme.FontBodyBold;
        _btnScanImage.Click += async (s, e) => await BrowseAndScanBillImageAsync();

        _txtFilePath = new TextBox
        {
            ReadOnly = true,
            PlaceholderText = "Select an Excel/CSV file or a bill photo (.jpg, .png)...",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 5, 8, 5),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = AppTheme.FontBody
        };

        var lblSheet = new Label
        {
            Text = "Sheet:",
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            Margin = new Padding(0, 0, 4, 0)
        };

        _cmbWorksheet = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Enabled = false,
            Margin = new Padding(0, 4, 8, 4)
        };
        _cmbWorksheet.SelectedIndexChanged += (s, e) =>
        {
            if (_isSwitchingSheet || _cmbWorksheet.SelectedItem == null) return;
            LoadSelectedWorksheet();
        };

        var btnTemplate = new Button { Text = "📄 Excel Template", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 2) };
        AppTheme.StyleSecondaryButton(btnTemplate);
        btnTemplate.Click += (s, e) => DownloadTemplate();

        pnlFile.Controls.Add(btnBrowse, 0, 0);
        pnlFile.Controls.Add(_btnScanImage, 1, 0);
        pnlFile.Controls.Add(_txtFilePath, 2, 0);
        pnlFile.Controls.Add(lblSheet, 3, 0);
        pnlFile.Controls.Add(_cmbWorksheet, 4, 0);
        pnlFile.Controls.Add(btnTemplate, 5, 0);

        // 2. Pricing & Import Options Card
        var pnlOptions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 3,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlOptions.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        pnlOptions.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        pnlOptions.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));

        var lblTransport = new Label { Text = "Transport Charges (PKR):", Font = AppTheme.FontBodyBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
        var lblProfit = new Label { Text = "Profit Added (PKR):", Font = AppTheme.FontBodyBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
        var lblDup = new Label { Text = "If Product Already Exists:", Font = AppTheme.FontBodyBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
        var lblFallbackCat = new Label { Text = "Default Category (if blank):", Font = AppTheme.FontBodyBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };

        _numTransport = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Maximum = 10000000,
            DecimalPlaces = 2,
            ThousandsSeparator = true,
            Value = 0,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 4, 14, 4)
        };
        _numTransport.ValueChanged += (s, e) => RecalculatePreviewPrices();

        _numProfit = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Maximum = 10000000,
            DecimalPlaces = 2,
            ThousandsSeparator = true,
            Value = 0,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 4, 14, 4)
        };
        _numProfit.ValueChanged += (s, e) => RecalculatePreviewPrices();

        _cmbDuplicateMode = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 4, 14, 4)
        };
        _cmbDuplicateMode.Items.Add("Skip Existing Products");
        _cmbDuplicateMode.Items.Add("Update Price & Add Stock");
        _cmbDuplicateMode.SelectedIndex = 0;

        _cmbFallbackCategory = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 4, 0, 4)
        };
        foreach (var c in _categories)
        {
            _cmbFallbackCategory.Items.Add(c);
        }
        _cmbFallbackCategory.DisplayMember = nameof(CategoryDto.Name);
        if (_cmbFallbackCategory.Items.Count > 0)
            _cmbFallbackCategory.SelectedIndex = 0;

        _chkAutoCalcSale = new CheckBox
        {
            Text = "Auto-calculate Sale Price = (Purchase + Transport) + Profit",
            Checked = true,
            Dock = DockStyle.Fill,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextPrimary
        };
        _chkAutoCalcSale.CheckedChanged += (s, e) => RecalculatePreviewPrices();

        _chkCreateCategories = new CheckBox
        {
            Text = "Auto-create missing categories",
            Checked = true,
            Dock = DockStyle.Fill,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextPrimary
        };

        _chkEnableUrduOcr = new CheckBox
        {
            Text = "Urdu + English Bill OCR & Auto-Translate",
            Checked = true,
            Dock = DockStyle.Fill,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextPrimary
        };

        pnlOptions.Controls.Add(lblTransport, 0, 0);
        pnlOptions.Controls.Add(lblProfit, 1, 0);
        pnlOptions.Controls.Add(lblDup, 2, 0);
        pnlOptions.Controls.Add(lblFallbackCat, 3, 0);

        pnlOptions.Controls.Add(_numTransport, 0, 1);
        pnlOptions.Controls.Add(_numProfit, 1, 1);
        pnlOptions.Controls.Add(_cmbDuplicateMode, 2, 1);
        pnlOptions.Controls.Add(_cmbFallbackCategory, 3, 1);

        pnlOptions.Controls.Add(_chkAutoCalcSale, 0, 2);
        pnlOptions.SetColumnSpan(_chkAutoCalcSale, 2);
        pnlOptions.Controls.Add(_chkCreateCategories, 2, 2);
        pnlOptions.Controls.Add(_chkEnableUrduOcr, 3, 2);

        // 3. Formula Banner
        var pnlFormula = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(240, 249, 255),
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 0, 6)
        };
        _lblFormulaBanner = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.NavyPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        };
        pnlFormula.Controls.Add(_lblFormulaBanner);

        // 4. Search & Manual Edit Toolbar
        var pnlSearch = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(8, 5, 8, 5),
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));

        var lblSearch = new Label
        {
            Text = "🔍 Search:",
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _txtSearch = new TextBox
        {
            PlaceholderText = "Search by product name, category, barcode, size, or color...",
            Dock = DockStyle.Fill,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 2, 8, 2)
        };
        _txtSearch.TextChanged += (s, e) => PopulateGrid();

        var btnClearSearch = new Button { Text = "✕ Clear", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 6, 1) };
        AppTheme.StyleSecondaryButton(btnClearSearch);
        btnClearSearch.Click += (s, e) => { _txtSearch.Text = ""; _txtSearch.Focus(); };

        var btnAddRow = new Button { Text = "＋ Add Row", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 6, 1) };
        AppTheme.StyleSecondaryButton(btnAddRow);
        btnAddRow.Click += (s, e) => AddManualRow();

        var btnRemoveRow = new Button { Text = "🗑 Delete Row", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 1) };
        AppTheme.StyleSecondaryButton(btnRemoveRow);
        btnRemoveRow.ForeColor = AppTheme.AccentDanger;
        btnRemoveRow.Click += (s, e) => DeleteSelectedRow();

        pnlSearch.Controls.Add(lblSearch, 0, 0);
        pnlSearch.Controls.Add(_txtSearch, 1, 0);
        pnlSearch.Controls.Add(btnClearSearch, 2, 0);
        pnlSearch.Controls.Add(btnAddRow, 3, 0);
        pnlSearch.Controls.Add(btnRemoveRow, 4, 0);

        // 5. Split Workspace: Left = Editable Preview Grid, Right = Zoomable Bill Photo Viewer
        _splitWorkspace = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 6,
            Panel2Collapsed = true,
            BackColor = AppTheme.BorderDefault
        };

        _gridPreview = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 36,
            RowTemplate = { Height = 32 },
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Padding = new Padding(4, 0, 4, 0)
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 4, 0)
            }
        };

        _gridPreview.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Include", HeaderText = "✓", FillWeight = 30 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "RowNum", HeaderText = "Row", FillWeight = 38, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 115, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Product Name", FillWeight = 165 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 95 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Unit", HeaderText = "Unit", FillWeight = 50 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "SheetPurchase", HeaderText = "Bill Purch.", FillWeight = 82 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "FinalPurchase", HeaderText = "Final Purch.", FillWeight = 85, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "SalePrice", HeaderText = "Sale Price", FillWeight = 82, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Stock", HeaderText = "Stock", FillWeight = 52 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Barcode", HeaderText = "Barcode / SKU", FillWeight = 95 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Size", HeaderText = "Size", FillWeight = 48 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Color", HeaderText = "Color", FillWeight = 58 });

        _gridPreview.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (_gridPreview.IsCurrentCellDirty && _gridPreview.CurrentCell is DataGridViewCheckBoxCell)
                _gridPreview.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _gridPreview.CellValueChanged += GridPreview_CellValueChanged;
        _splitWorkspace.Panel1.Controls.Add(_gridPreview);

        // Right panel: Zoomable / Rotatable Bill Viewer
        var pnlBillContainer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.BackgroundCard
        };
        pnlBillContainer.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        pnlBillContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var billToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppTheme.NavyPrimary,
            Padding = new Padding(6, 4, 6, 4)
        };

        _lblImageZoom = new Label
        {
            Text = "📷 Bill (100%)",
            ForeColor = AppTheme.SecondaryBackground,
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            Margin = new Padding(0, 5, 10, 0)
        };

        Button MakeMiniBtn(string text, EventHandler onClick)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.NavyPrimary,
                Font = AppTheme.FontSmall,
                Margin = new Padding(0, 1, 4, 0),
                Cursor = Cursors.Hand
            };
            b.Click += onClick;
            return b;
        }

        billToolbar.Controls.Add(_lblImageZoom);
        billToolbar.Controls.Add(MakeMiniBtn("🔍+", (_, __) => AdjustBillZoom(0.25f)));
        billToolbar.Controls.Add(MakeMiniBtn("🔍-", (_, __) => AdjustBillZoom(-0.25f)));
        billToolbar.Controls.Add(MakeMiniBtn("Fit", (_, __) => FitBillImage()));
        billToolbar.Controls.Add(MakeMiniBtn("↻ 90°", (_, __) => RotateBillImage()));
        billToolbar.Controls.Add(MakeMiniBtn("📝 OCR Text", (_, __) => ShowRawOcrTextDialog()));

        _pnlImageScroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(226, 232, 240)
        };
        _picBill = new PictureBox
        {
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(0, 0),
            BackColor = Color.Transparent
        };
        _pnlImageScroll.MouseWheel += (s, e) =>
        {
            if (ModifierKeys == Keys.Control || _loadedBillImage != null)
            {
                AdjustBillZoom(e.Delta > 0 ? 0.15f : -0.15f);
            }
        };
        _pnlImageScroll.Controls.Add(_picBill);

        pnlBillContainer.Controls.Add(billToolbar, 0, 0);
        pnlBillContainer.Controls.Add(_pnlImageScroll, 0, 1);
        _splitWorkspace.Panel2.Controls.Add(pnlBillContainer);

        // 6. Footer
        var pnlFooter = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0, 8, 0, 0)
        };
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270F));

        _lblSummary = new Label
        {
            Text = "No file or bill image loaded yet.",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var btnCancel = new Button { Text = "Cancel", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 10, 2) };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        _btnImport = new Button
        {
            Text = "✅ Import Selected Products",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 0, 2),
            Enabled = false
        };
        StyleImportButton(false);
        _btnImport.Click += async (s, e) => await ExecuteImportAsync();

        pnlFooter.Controls.Add(_lblSummary, 0, 0);
        pnlFooter.Controls.Add(btnCancel, 1, 0);
        pnlFooter.Controls.Add(_btnImport, 2, 0);

        root.Controls.Add(pnlHeader, 0, 0);
        root.Controls.Add(pnlFile, 0, 1);
        root.Controls.Add(pnlOptions, 0, 2);
        root.Controls.Add(pnlFormula, 0, 3);
        root.Controls.Add(pnlSearch, 0, 4);
        root.Controls.Add(_splitWorkspace, 0, 5);
        root.Controls.Add(pnlFooter, 0, 6);

        Controls.Add(root);
    }

    private void BrowseAndLoadFile()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Select Product Excel or CSV File",
            Filter = "Excel & CSV Files (*.xlsx;*.xlsm;*.csv)|*.xlsx;*.xlsm;*.csv|Excel Files (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|CSV Files (*.csv)|*.csv"
        };

        if (ofd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            ClearBillImageViewer();
            _txtFilePath.Text = ofd.FileName;
            _isSwitchingSheet = true;
            _cmbWorksheet.Items.Clear();

            var sheets = ExcelProductImportService.GetWorksheetNames(ofd.FileName);
            if (sheets.Count > 0)
            {
                foreach (var s in sheets)
                    _cmbWorksheet.Items.Add(s);

                string? best = ExcelProductImportService.DetectBestWorksheetName(ofd.FileName);
                int idx = best != null ? sheets.FindIndex(s => s.Equals(best, StringComparison.OrdinalIgnoreCase)) : 0;
                _cmbWorksheet.SelectedIndex = idx >= 0 ? idx : 0;
                _cmbWorksheet.Enabled = sheets.Count > 1;
            }
            else
            {
                _cmbWorksheet.Enabled = false;
            }
            _isSwitchingSheet = false;

            string? selectedSheet = _cmbWorksheet.SelectedItem?.ToString();
            SetLoadedRows(ExcelProductImportService.ParseFile(ofd.FileName, selectedSheet));
        }
        catch (Exception ex)
        {
            _isSwitchingSheet = false;
            UIHelper.ShowError($"Failed to read file: {ex.Message}");
        }
    }

    private async Task BrowseAndScanBillImageAsync()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Select Printed or Handwritten Bill Image",
            Filter = "Bill Images (*.jpg;*.jpeg;*.png;*.bmp;*.webp)|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All Files (*.*)|*.*"
        };

        if (ofd.ShowDialog(this) != DialogResult.OK)
            return;

        string imagePath = ofd.FileName;
        bool useUrdu = _chkEnableUrduOcr.Checked;

        _txtFilePath.Text = imagePath;
        _cmbWorksheet.Items.Clear();
        _cmbWorksheet.Enabled = false;

        ShowBillImageInViewer(imagePath);

        _btnScanImage.Enabled = false;
        _btnScanImage.Text = "⏳ Scanning...";
        _lblSummary.Text = "Scanning bill image offline (English + Urdu OCR & Math Verification)...";
        Cursor = Cursors.WaitCursor;

        try
        {
            BillImageExtractionResult extraction;
            AiBillScannerSettingsDto? aiSettings = _settingService != null
                ? await AiBillScannerService.GetSettingsAsync(_settingService)
                : null;

            bool useAiApi = aiSettings != null &&
                            !string.Equals(aiSettings.Provider, "Offline", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrWhiteSpace(aiSettings.ApiKey);

            if (useAiApi)
            {
                await AiBillScannerService.EnsureCanScanAsync(_settingService!);
                _lblSummary.Text = $"Scanning handwritten bill with {aiSettings!.Provider} ({aiSettings.Model})...";
                extraction = await AiBillScannerService.ExtractFromImageAsync(imagePath, aiSettings);
                await AiBillScannerService.RecordSuccessfulScanAsync(_settingService!);
                await RefreshQuotaBadgeAsync();
            }
            else
            {
                _lblSummary.Text = "Scanning bill image offline (no API key set in Settings)...";
                extraction = await Task.Run(() => BillImageImportService.ExtractFromImage(imagePath, useUrdu));
            }

            _lastRawOcrText = extraction.RawOcrText;
            SetLoadedRows(extraction.Rows);

            if (extraction.Rows.Count == 0)
            {
                string tip = useAiApi
                    ? "You can view the zoomed bill photo on the right and click '＋ Add Row' to enter items quickly."
                    : "Tip: For handwritten Urdu/English bills, paste a free OpenRouter API key in Settings → General Info → AI Bill Scanner for 95%+ accuracy.";
                UIHelper.ShowWarning($"Could not extract product rows from this photo.\n\n{tip}");
            }
            else if (useAiApi)
            {
                _lblSummary.Text = $"Extracted {extraction.Rows.Count} rows via {extraction.LanguagesUsed}   |   Selected for Import: {_includedRows.Count(r => r.IsValid)}";
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Bill scan failed: {ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnScanImage.Enabled = true;
            _btnScanImage.Text = "📷 Scan Bill Image";
        }
    }

    private async Task RefreshQuotaBadgeAsync()
    {
        if (_settingService == null || _lblQuotaBadge == null) return;
        try
        {
            var aiSettings = await AiBillScannerService.GetSettingsAsync(_settingService);
            bool useAi = !string.Equals(aiSettings.Provider, "Offline", StringComparison.OrdinalIgnoreCase) &&
                         !string.IsNullOrWhiteSpace(aiSettings.ApiKey);
            if (!useAi)
            {
                _lblQuotaBadge.Text = "📷 Mode: Offline OCR (No API)";
                _lblQuotaBadge.BackColor = AppTheme.BackgroundCard;
                _lblQuotaBadge.ForeColor = AppTheme.TextSecondary;
                return;
            }

            var status = await AiBillScannerService.GetQuotaStatusAsync(_settingService);
            if (status.DailyLimit <= 0)
            {
                _lblQuotaBadge.Text = $"📊 Bills Scanned Today: {status.UsedToday} (Unlimited)";
                _lblQuotaBadge.BackColor = Color.FromArgb(240, 253, 244);
                _lblQuotaBadge.ForeColor = Color.FromArgb(22, 101, 52);
            }
            else if (status.RemainingToday <= 0)
            {
                _lblQuotaBadge.Text = $"📊 Bills Left Today: 0 / {status.DailyLimit} (Limit Reached)";
                _lblQuotaBadge.BackColor = Color.FromArgb(254, 226, 226);
                _lblQuotaBadge.ForeColor = Color.FromArgb(153, 27, 27);
            }
            else if (status.RemainingToday <= 5)
            {
                _lblQuotaBadge.Text = $"📊 Bills Left Today: {status.RemainingToday} / {status.DailyLimit}";
                _lblQuotaBadge.BackColor = Color.FromArgb(254, 249, 195);
                _lblQuotaBadge.ForeColor = Color.FromArgb(133, 77, 14);
            }
            else
            {
                _lblQuotaBadge.Text = $"📊 Bills Left Today: {status.RemainingToday} / {status.DailyLimit}";
                _lblQuotaBadge.BackColor = Color.FromArgb(240, 253, 244);
                _lblQuotaBadge.ForeColor = Color.FromArgb(22, 101, 52);
            }
        }
        catch
        {
            // Ignore non-critical badge refresh errors
        }
    }

    private void ShowBillImageInViewer(string imagePath)
    {
        try
        {
            _loadedBillImage?.Dispose();
            using var fs = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            _loadedBillImage = Image.FromStream(fs);
            _picBill.Image = _loadedBillImage;
            _splitWorkspace.Panel2Collapsed = false;
            if (_splitWorkspace.Width > 300)
                _splitWorkspace.SplitterDistance = (int)(_splitWorkspace.Width * 0.62);
            FitBillImage();
        }
        catch
        {
            ClearBillImageViewer();
        }
    }

    private void ClearBillImageViewer()
    {
        _picBill.Image = null;
        _loadedBillImage?.Dispose();
        _loadedBillImage = null;
        _lastRawOcrText = string.Empty;
        _splitWorkspace.Panel2Collapsed = true;
    }

    private void FitBillImage()
    {
        if (_loadedBillImage == null) return;
        int availW = Math.Max(200, _pnlImageScroll.ClientSize.Width - 20);
        _zoomFactor = (float)availW / Math.Max(1, _loadedBillImage.Width);
        ApplyBillZoom();
    }

    private void AdjustBillZoom(float delta)
    {
        if (_loadedBillImage == null) return;
        _zoomFactor = Math.Clamp(_zoomFactor + delta, 0.25f, 4.0f);
        ApplyBillZoom();
    }

    private void ApplyBillZoom()
    {
        if (_loadedBillImage == null) return;
        int w = Math.Max(120, (int)Math.Round(_loadedBillImage.Width * _zoomFactor));
        int h = Math.Max(120, (int)Math.Round(_loadedBillImage.Height * _zoomFactor));
        _picBill.Size = new Size(w, h);
        _lblImageZoom.Text = $"📷 Bill ({Math.Round(_zoomFactor * 100)}%)";
    }

    private void RotateBillImage()
    {
        if (_loadedBillImage == null) return;
        _loadedBillImage.RotateFlip(RotateFlipType.Rotate90FlipNone);
        _picBill.Invalidate();
        FitBillImage();
    }

    private void ShowRawOcrTextDialog()
    {
        using var dlg = new Form
        {
            Text = "Raw Extracted OCR Text",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(640, 480),
            BackColor = AppTheme.BackgroundDark
        };
        var txt = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            Font = new Font("Consolas", 10f),
            Text = string.IsNullOrWhiteSpace(_lastRawOcrText) ? "(No raw OCR text available)" : _lastRawOcrText
        };
        dlg.Controls.Add(txt);
        dlg.ShowDialog(this);
    }

    private void AddManualRow()
    {
        var row = new ExcelProductImportRow
        {
            RowNumber = _rows.Count + 1,
            Name = "New Item",
            CategoryName = (_cmbFallbackCategory.SelectedItem as CategoryDto)?.Name ?? "",
            Unit = "Pcs",
            SheetPurchasePrice = 0m,
            Stock = 1,
            MinimumStock = 5,
            StatusNote = "Manual Entry"
        };
        _rows.Add(row);
        _includedRows.Add(row);
        PopulateGrid();

        if (_gridPreview.Rows.Count > 0)
        {
            int last = _gridPreview.Rows.Count - 1;
            _gridPreview.CurrentCell = _gridPreview.Rows[last].Cells["ProductName"];
            _gridPreview.BeginEdit(true);
        }
    }

    private void DeleteSelectedRow()
    {
        if (_gridPreview.CurrentRow?.Tag is not ExcelProductImportRow row)
            return;

        _rows.Remove(row);
        _includedRows.Remove(row);
        PopulateGrid();
    }

    private void LoadSelectedWorksheet()
    {
        if (string.IsNullOrWhiteSpace(_txtFilePath.Text)) return;
        try
        {
            string? sheet = _cmbWorksheet.SelectedItem?.ToString();
            SetLoadedRows(ExcelProductImportService.ParseFile(_txtFilePath.Text, sheet));
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to read worksheet: {ex.Message}");
        }
    }

    private void SetLoadedRows(List<ExcelProductImportRow> rows)
    {
        _rows = rows;
        _includedRows.Clear();
        foreach (var r in _rows)
        {
            if (r.IsValid)
                _includedRows.Add(r);
        }
        if (_txtSearch != null && !string.IsNullOrEmpty(_txtSearch.Text))
            _txtSearch.Text = "";
        else
            PopulateGrid();
    }

    private void DownloadTemplate()
    {
        using var sfd = new SaveFileDialog
        {
            Title = "Save Sample Product Import Template",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = "WWM-Product-Import-Template.xlsx"
        };

        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            ExcelProductImportService.CreateSampleTemplate(sfd.FileName);
            UIHelper.ShowSuccess($"Sample Excel template saved to:\n{sfd.FileName}");
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to create template: {ex.Message}");
        }
    }

    private void PopulateGrid()
    {
        _isUpdatingGrid = true;
        _gridPreview.Rows.Clear();

        decimal transport = _numTransport.Value;
        decimal profit = _numProfit.Value;
        bool autoCalcSale = _chkAutoCalcSale.Checked;
        string term = _txtSearch?.Text.Trim() ?? string.Empty;

        var visibleRows = string.IsNullOrEmpty(term)
            ? _rows
            : _rows.Where(r =>
                r.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (r.Barcode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.Size?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.Color?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

        foreach (var row in visibleRows)
        {
            decimal finalPurchase = ExcelProductImportService.CalculateFinalPurchasePrice(row.SheetPurchasePrice, transport);
            decimal finalSale = ExcelProductImportService.CalculateSalePrice(finalPurchase, profit, row.SheetSellingPrice, autoCalcSale);

            string status = BuildStatusText(row);
            bool isChecked = _includedRows.Contains(row);
            int idx = _gridPreview.Rows.Add(
                isChecked,
                row.RowNumber,
                status,
                row.Name,
                string.IsNullOrWhiteSpace(row.CategoryName) ? "(Default)" : row.CategoryName,
                row.Unit,
                row.SheetPurchasePrice.ToString("0.##"),
                finalPurchase.ToString("N2"),
                finalSale.ToString("N2"),
                row.Stock,
                row.Barcode ?? "(Auto WWM-)",
                row.Size ?? "",
                row.Color ?? ""
            );

            _gridPreview.Rows[idx].Tag = row;
            if (!row.IsValid)
            {
                _gridPreview.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
                _gridPreview.Rows[idx].DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
            }
            else if (row.StatusNote?.Contains("Check", StringComparison.OrdinalIgnoreCase) == true)
            {
                _gridPreview.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
                _gridPreview.Rows[idx].DefaultCellStyle.ForeColor = Color.FromArgb(133, 77, 14);
            }
            else if (row.StatusNote?.Contains("Verified", StringComparison.OrdinalIgnoreCase) == true)
            {
                _gridPreview.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(240, 253, 244);
                _gridPreview.Rows[idx].DefaultCellStyle.ForeColor = Color.FromArgb(22, 101, 52);
            }
        }

        _isUpdatingGrid = false;
        UpdateFormulaBanner();
        UpdateSummary();
    }

    private static string BuildStatusText(ExcelProductImportRow row)
    {
        if (!row.IsValid)
            return row.ValidationError!;

        if (!string.IsNullOrWhiteSpace(row.StatusNote))
            return row.MergedCount > 1 ? $"{row.StatusNote} (Merged {row.MergedCount}x)" : row.StatusNote;

        return row.MergedCount > 1 ? $"Ready (Merged {row.MergedCount}x)" : "Ready";
    }

    private void RecalculatePreviewPrices()
    {
        UpdateFormulaBanner();
        if (_gridPreview.Rows.Count == 0) return;

        _isUpdatingGrid = true;
        decimal transport = _numTransport.Value;
        decimal profit = _numProfit.Value;
        bool autoCalcSale = _chkAutoCalcSale.Checked;

        foreach (DataGridViewRow gridRow in _gridPreview.Rows)
        {
            if (gridRow.Tag is not ExcelProductImportRow row) continue;
            decimal finalPurchase = ExcelProductImportService.CalculateFinalPurchasePrice(row.SheetPurchasePrice, transport);
            decimal finalSale = ExcelProductImportService.CalculateSalePrice(finalPurchase, profit, row.SheetSellingPrice, autoCalcSale);

            gridRow.Cells["FinalPurchase"].Value = finalPurchase.ToString("N2");
            gridRow.Cells["SalePrice"].Value = finalSale.ToString("N2");
        }
        _isUpdatingGrid = false;
    }

    private void GridPreview_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (_isUpdatingGrid || e.RowIndex < 0) return;

        var gridRow = _gridPreview.Rows[e.RowIndex];
        if (gridRow.Tag is not ExcelProductImportRow row) return;

        string colName = _gridPreview.Columns[e.ColumnIndex].Name;
        if (colName == "Include")
        {
            bool isChecked = gridRow.Cells["Include"].Value is bool b && b;
            if (isChecked)
                _includedRows.Add(row);
            else
                _includedRows.Remove(row);
            UpdateSummary();
            return;
        }

        row.Name = gridRow.Cells["ProductName"].Value?.ToString()?.Trim() ?? "";
        var catText = gridRow.Cells["Category"].Value?.ToString()?.Trim() ?? "";
        row.CategoryName = catText == "(Default)" ? "" : catText;
        row.Unit = ExcelProductImportService.NormalizeUnit(gridRow.Cells["Unit"].Value?.ToString());

        if (decimal.TryParse(gridRow.Cells["SheetPurchase"].Value?.ToString()?.Replace(",", ""), out decimal p) && p >= 0)
            row.SheetPurchasePrice = p;
        if (int.TryParse(gridRow.Cells["Stock"].Value?.ToString()?.Replace(",", ""), out int st) && st >= 0)
            row.Stock = st;

        var code = gridRow.Cells["Barcode"].Value?.ToString()?.Trim();
        row.Barcode = string.IsNullOrWhiteSpace(code) || code == "(Auto WWM-)" ? null : code;
        row.Size = gridRow.Cells["Size"].Value?.ToString()?.Trim();
        row.Color = gridRow.Cells["Color"].Value?.ToString()?.Trim();

        row.ValidationError = string.IsNullOrWhiteSpace(row.Name) ? "Product Name is required" : null;
        if (row.IsValid && row.StatusNote?.Contains("Check", StringComparison.OrdinalIgnoreCase) == true)
        {
            row.StatusNote = "✓ Edited";
            gridRow.DefaultCellStyle.BackColor = AppTheme.BackgroundCard;
            gridRow.DefaultCellStyle.ForeColor = AppTheme.TextPrimary;
        }
        gridRow.Cells["Status"].Value = BuildStatusText(row);

        RecalculatePreviewPrices();
        UpdateSummary();
    }

    private void UpdateFormulaBanner()
    {
        decimal transport = _numTransport?.Value ?? 0m;
        decimal profit = _numProfit?.Value ?? 0m;
        decimal samplePurchase = 400m;
        decimal sampleFinalPurchase = ExcelProductImportService.CalculateFinalPurchasePrice(samplePurchase, transport);
        decimal sampleSale = ExcelProductImportService.CalculateSalePrice(sampleFinalPurchase, profit);

        _lblFormulaBanner.Text =
            $"Formula: Final Purchase = Bill/Sheet Purchase + {transport:N0}  |  " +
            $"Sale Price = Final Purchase + {profit:N0}   " +
            $"(Example: {samplePurchase:N0} + {transport:N0} = {sampleFinalPurchase:N0} → Sale: {sampleSale:N0})";
    }

    private void UpdateSummary()
    {
        int total = _rows.Count;
        int showing = _gridPreview.Rows.Count;
        int selected = _includedRows.Count(r => r.IsValid);
        int errors = _rows.Count(r => !r.IsValid);

        _lblSummary.Text = total == 0
            ? "No file or bill image loaded yet."
            : (showing == total
                ? $"Loaded Rows: {total}   |   Selected for Import: {selected}   |   Errors: {errors}"
                : $"Showing: {showing} of {total}   |   Selected for Import: {selected}   |   Errors: {errors}");
        bool canImport = selected > 0;
        _btnImport.Enabled = canImport;
        StyleImportButton(canImport);
    }

    private void StyleImportButton(bool enabled)
    {
        if (enabled)
        {
            AppTheme.StylePrimaryButton(_btnImport);
        }
        else
        {
            _btnImport.FlatStyle = FlatStyle.Flat;
            _btnImport.FlatAppearance.BorderSize = 1;
            _btnImport.FlatAppearance.BorderColor = AppTheme.BorderDefault;
            _btnImport.BackColor = Color.FromArgb(203, 213, 225);
            _btnImport.ForeColor = Color.FromArgb(71, 85, 105);
            _btnImport.Font = AppTheme.FontBodyBold;
        }
    }

    private async Task ExecuteImportAsync()
    {
        var selectedRows = _rows.Where(r => _includedRows.Contains(r) && r.IsValid).ToList();

        if (selectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select at least one valid row to import.");
            return;
        }

        int? fallbackCatId = (_cmbFallbackCategory.SelectedItem as CategoryDto)?.Id;
        var dupMode = _cmbDuplicateMode.SelectedIndex == 1
            ? BulkImportDuplicateMode.UpdatePriceAndAddStock
            : BulkImportDuplicateMode.SkipDuplicates;

        var request = new BulkImportProductRequest(
            Rows: selectedRows,
            TransportChargesPerUnit: _numTransport.Value,
            ProfitPerUnit: _numProfit.Value,
            UseCalculatedSalePrice: _chkAutoCalcSale.Checked,
            DuplicateMode: dupMode,
            CreateMissingCategories: _chkCreateCategories.Checked,
            FallbackCategoryId: fallbackCatId,
            UserId: _currentUserId
        );

        _btnImport.Enabled = false;
        _btnImport.Text = "Importing...";
        try
        {
            var result = await _productService.BulkImportProductsAsync(request);
            var msg = $"Import completed!\n\n" +
                      $"• Inserted New Products: {result.InsertedCount}\n" +
                      $"• Updated Existing Products: {result.UpdatedCount}\n" +
                      $"• Skipped: {result.SkippedCount}\n" +
                      $"• Created Categories: {result.CreatedCategoriesCount}";
            if (result.Errors.Count > 0)
            {
                msg += $"\n\nWarnings ({result.Errors.Count}):\n" + string.Join("\n", result.Errors.Take(5));
            }
            UIHelper.ShowSuccess(msg);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Import failed: {ex.Message}");
            _btnImport.Enabled = true;
            _btnImport.Text = "✅ Import Selected Products";
        }
    }
}
