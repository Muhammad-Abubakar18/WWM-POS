using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Constants;
using POSBilling.Desktop.Helpers;
using POSBilling.Desktop.Printing;

namespace POSBilling.Desktop.Forms.Products;

public sealed class BarcodePrintDialog : Form
{
    private readonly IBarcodeGeneratorService _barcodeService;
    private readonly ISettingService _settingService;
    private readonly List<LabelPrintItemDto> _items;

    private RadioButton _rdoBarcode = null!;
    private RadioButton _rdoQr = null!;
    private ComboBox _cmbPrinter = null!;
    private NumericUpDown _numWidthMm = null!;
    private NumericUpDown _numHeightMm = null!;
    private NumericUpDown _numOffsetXmm = null!;
    private NumericUpDown _numOffsetYmm = null!;
    private NumericUpDown _numProductFontSize = null!;
    private NumericUpDown _numPriceFontSize = null!;
    private NumericUpDown _numCodeSizePercent = null!;
    private CheckBox _chkShowStoreName = null!;
    private CheckBox _chkShowPrice = null!;
    private CheckBox _chkDiscountedPrice = null!;
    private TextBox _txtBulkPrice = null!;
    private TextBox _txtBulkDiscPrice = null!;
    private Button _btnApplyBulkPrices = null!;
    private DataGridView _gridItems = null!;
    private PictureBox _picPreview = null!;
    private Label _lblPreviewInfo = null!;
    private Label _lblTotalStickers = null!;
    private Button _btnAutoGenerate = null!;
    private Button _btnPreview = null!;
    private Button _btnPrint = null!;

    private string _storeName = AppConstants.AppName;
    private string _currency = AppConstants.DefaultCurrency;
    private LabelSettingsDto _settings = new();
    private readonly Dictionary<LabelPrintItemDto, decimal> _originalSellingPrices = new();
    private bool _isUpdatingCells;

    public IReadOnlyList<LabelPrintItemDto> Items => _items;

    public BarcodePrintDialog(
        IBarcodeGeneratorService barcodeService,
        ISettingService settingService,
        List<LabelPrintItemDto> items)
    {
        _barcodeService = barcodeService ?? throw new ArgumentNullException(nameof(barcodeService));
        _settingService = settingService ?? throw new ArgumentNullException(nameof(settingService));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        foreach (var item in _items)
        {
            _originalSellingPrices[item] = item.SellingPrice;
        }

        InitializeComponent();
        Load += async (_, __) => await LoadSettingsAndPopulateAsync();
    }

    private void InitializeComponent()
    {
        Text = "Generate & Print Barcode / QR Labels";
        StartPosition = FormStartPosition.CenterParent;
        var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 760);
        Size = new Size(Math.Min(1220, workArea.Width - 40), Math.Min(760, workArea.Height - 40));
        MinimumSize = new Size(880, 560);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // ── 1. HEADER (DPI-safe TableLayoutPanel) ────────────────────────────
        var pnlHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };
        pnlHeader.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
        };
        pnlHeader.Controls.Add(new Label
        {
            Text = "🏷 Barcode & QR Label Generator",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 2)
        }, 0, 0);
        pnlHeader.Controls.Add(new Label
        {
            Text = "Choose Barcode (Code 128) or QR Code, set quantities per product or variant, preview the sticker, and print.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0)
        }, 0, 1);

        // ── 2. FOOTER (DPI-safe TableLayoutPanel) ────────────────────────────
        var pnlFooter = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pnlFooter.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, pnlFooter.Width, 0);
        };

        _lblTotalStickers = new Label
        {
            Text = "Total Stickers: 0",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            UseMnemonic = false
        };
        pnlFooter.Controls.Add(_lblTotalStickers, 0, 0);

        var footerFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0)
        };

        _btnPrint = new Button
        {
            Text = "🖨 Print Labels",
            AutoSize = true,
            MinimumSize = new Size(140, 38),
            Height = 38,
            Padding = new Padding(14, 0, 14, 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseMnemonic = false
        };
        AppTheme.StylePrimaryButton(_btnPrint);
        _btnPrint.Click += (_, __) => ExecutePrint(preview: false);

        _btnPreview = new Button
        {
            Text = "👁 Print Preview",
            AutoSize = true,
            MinimumSize = new Size(135, 38),
            Height = 38,
            Padding = new Padding(12, 0, 12, 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0),
            UseMnemonic = false
        };
        AppTheme.StyleSecondaryButton(_btnPreview);
        _btnPreview.Click += (_, __) => ExecutePrint(preview: true);

        var btnClose = new Button
        {
            Text = "Close",
            AutoSize = true,
            MinimumSize = new Size(95, 38),
            Height = 38,
            Padding = new Padding(12, 0, 12, 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0)
        };
        AppTheme.StyleSecondaryButton(btnClose);
        btnClose.Click += (_, __) => Close();

        footerFlow.Controls.Add(_btnPrint);
        footerFlow.Controls.Add(_btnPreview);
        footerFlow.Controls.Add(btnClose);
        pnlFooter.Controls.Add(footerFlow, 1, 0);

        // ── 3. MAIN SPLIT (Left: Options + Grid | Right: Live Sticker Preview)
        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(16)
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 67F));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));

        var leftPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 12, 0)
        };

        // Options GroupBox with explicit compact height so toolbar + grid always have full room
        var grpOptions = new GroupBox
        {
            Text = "Label Format && Printer",
            Dock = DockStyle.Top,
            Height = 202,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(10, 6, 10, 6)
        };

        var optionsTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Margin = new Padding(0)
        };
        optionsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        optionsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        optionsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        optionsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        optionsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        optionsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));

        // Row 0: Code Type + Store/Price/Discount toggles
        var row1Flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 4)
        };

        _rdoBarcode = new RadioButton { Text = "Barcode (128)", AutoSize = true, Checked = true, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 10, 2), UseMnemonic = false };
        _rdoQr = new RadioButton { Text = "QR Code", AutoSize = true, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 12, 2), UseMnemonic = false };
        _rdoBarcode.CheckedChanged += (_, __) => RefreshPreview();
        _rdoQr.CheckedChanged += (_, __) => RefreshPreview();

        _chkShowStoreName = new CheckBox { Text = "Store Name", AutoSize = true, Checked = true, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 10, 2), UseMnemonic = false };
        _chkShowPrice = new CheckBox { Text = "Price", AutoSize = true, Checked = true, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 10, 2), UseMnemonic = false };
        _chkDiscountedPrice = new CheckBox { Text = "Discount Price", AutoSize = true, Checked = false, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 0, 2), UseMnemonic = false };
        _chkShowStoreName.CheckedChanged += (_, __) => RefreshPreview();
        _chkShowPrice.CheckedChanged += (_, __) => RefreshPreview();
        _chkDiscountedPrice.CheckedChanged += (_, __) =>
        {
            if (_gridItems?.Columns["ColDiscPrice"] != null)
                _gridItems.Columns["ColDiscPrice"].Visible = _chkDiscountedPrice.Checked;
            if (_txtBulkDiscPrice != null)
                _txtBulkDiscPrice.Enabled = _chkDiscountedPrice.Checked;
            ApplyDiscountModeToGrid(_chkDiscountedPrice.Checked);
            RefreshPreview();
        };

        row1Flow.Controls.AddRange(new Control[] { _rdoBarcode, _rdoQr, _chkShowStoreName, _chkShowPrice, _chkDiscountedPrice });

        // Row 1: Printer selector on its own clean row
        var row2Table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 4)
        };
        row2Table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row2Table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        row2Table.Controls.Add(new Label { Text = "Printer:", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 6, 8, 0) }, 0, 0);
        _cmbPrinter = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 2, 0, 2)
        };
        try
        {
            foreach (string p in PrinterSettings.InstalledPrinters)
                _cmbPrinter.Items.Add(p);
        }
        catch { }
        row2Table.Controls.Add(_cmbPrinter, 1, 0);

        // Row 2: Sticker dimensions (W x H mm)
        var row3Flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 4)
        };
        row3Flow.Controls.Add(new Label { Text = "Width (mm):", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 5, 4, 0) });
        _numWidthMm = new NumericUpDown { Width = 58, Minimum = 20, Maximum = 150, Value = 50, Margin = new Padding(0, 2, 12, 2) };
        row3Flow.Controls.Add(_numWidthMm);
        row3Flow.Controls.Add(new Label { Text = "Height (mm):", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 5, 4, 0) });
        _numHeightMm = new NumericUpDown { Width = 58, Minimum = 15, Maximum = 120, Value = 25, Margin = new Padding(0, 2, 12, 2) };
        row3Flow.Controls.Add(_numHeightMm);
        row3Flow.Controls.Add(new Label { Text = "Offset X:", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 5, 4, 0) });
        _numOffsetXmm = new NumericUpDown { Width = 58, DecimalPlaces = 1, Increment = 0.5M, Minimum = -15.0M, Maximum = 15.0M, Value = 0.0M, Margin = new Padding(0, 2, 10, 2) };
        row3Flow.Controls.Add(_numOffsetXmm);
        row3Flow.Controls.Add(new Label { Text = "Offset Y:", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 5, 4, 0) });
        _numOffsetYmm = new NumericUpDown { Width = 58, DecimalPlaces = 1, Increment = 0.5M, Minimum = -15.0M, Maximum = 15.0M, Value = 0.0M, Margin = new Padding(0, 2, 0, 2) };
        row3Flow.Controls.Add(_numOffsetYmm);

        _numWidthMm.ValueChanged += (_, __) => RefreshPreview();
        _numHeightMm.ValueChanged += (_, __) => RefreshPreview();
        _numOffsetXmm.ValueChanged += (_, __) => RefreshPreview();
        _numOffsetYmm.ValueChanged += (_, __) => RefreshPreview();

        // Row 3: Font sizes & QR/Bar Size %
        var row4Flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0)
        };

        row4Flow.Controls.Add(new Label { Text = "Name (pt):", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 5, 4, 0) });
        _numProductFontSize = new NumericUpDown
        {
            Width = 54,
            DecimalPlaces = 1,
            Increment = 0.5M,
            Minimum = 4.5M,
            Maximum = 16.0M,
            Value = 7.0M,
            Margin = new Padding(0, 2, 10, 2)
        };
        row4Flow.Controls.Add(_numProductFontSize);

        row4Flow.Controls.Add(new Label { Text = "Price (pt):", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 5, 4, 0) });
        _numPriceFontSize = new NumericUpDown
        {
            Width = 54,
            DecimalPlaces = 1,
            Increment = 0.5M,
            Minimum = 4.5M,
            Maximum = 16.0M,
            Value = 7.5M,
            Margin = new Padding(0, 2, 10, 2)
        };
        row4Flow.Controls.Add(_numPriceFontSize);

        row4Flow.Controls.Add(new Label { Text = "QR/Bar %:", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 5, 4, 0) });
        _numCodeSizePercent = new NumericUpDown
        {
            Width = 54,
            Increment = 5,
            Minimum = 40,
            Maximum = 100,
            Value = 100,
            Margin = new Padding(0, 2, 10, 2)
        };
        row4Flow.Controls.Add(_numCodeSizePercent);

        var btnSavePrefs = MakeToolbarButton("💾 Save Sizes", false);
        btnSavePrefs.Margin = new Padding(0, 0, 0, 0);
        btnSavePrefs.Click += async (_, __) =>
        {
            await _barcodeService.SaveLabelSettingsAsync(BuildRequest().Settings);
            UIHelper.ShowSuccess("Label size & font preferences saved.");
        };
        row4Flow.Controls.Add(btnSavePrefs);

        _numProductFontSize.ValueChanged += (_, __) => RefreshPreview();
        _numPriceFontSize.ValueChanged += (_, __) => RefreshPreview();
        _numCodeSizePercent.ValueChanged += (_, __) => RefreshPreview();

        // Row 4: Bulk Price & Discount Price override for all selected rows
        var row5Flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 0)
        };

        row5Flow.Controls.Add(new Label { Text = "All Price:", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 6, 4, 0) });
        _txtBulkPrice = new TextBox
        {
            Width = 85,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 3, 12, 2)
        };
        row5Flow.Controls.Add(_txtBulkPrice);

        row5Flow.Controls.Add(new Label { Text = "All Disc. Price:", AutoSize = true, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 6, 4, 0) });
        _txtBulkDiscPrice = new TextBox
        {
            Width = 85,
            Enabled = false,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 3, 12, 2)
        };
        row5Flow.Controls.Add(_txtBulkDiscPrice);

        _btnApplyBulkPrices = MakeToolbarButton("Apply to Selected", false);
        _btnApplyBulkPrices.Margin = new Padding(0);
        _btnApplyBulkPrices.Click += (_, __) => ApplyBulkPricesToSelected();
        _txtBulkPrice.TextChanged += (_, __) => OnBulkPriceTextChanged();
        _txtBulkDiscPrice.TextChanged += (_, __) => OnBulkPriceTextChanged();
        _txtBulkPrice.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { ApplyBulkPricesToSelected(); e.SuppressKeyPress = true; } };
        _txtBulkDiscPrice.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { ApplyBulkPricesToSelected(); e.SuppressKeyPress = true; } };
        row5Flow.Controls.Add(_btnApplyBulkPrices);

        optionsTable.Controls.Add(row1Flow, 0, 0);
        optionsTable.Controls.Add(row2Table, 0, 1);
        optionsTable.Controls.Add(row3Flow, 0, 2);
        optionsTable.Controls.Add(row4Flow, 0, 3);
        optionsTable.Controls.Add(row5Flow, 0, 4);
        grpOptions.Controls.Add(optionsTable);

        // Toolbar (compact labels so all 4 buttons fit cleanly side-by-side)
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 4)
        };

        var btnSelectAll = MakeToolbarButton("Select All", false);
        btnSelectAll.Click += (_, __) => SetAllSelected(true);

        var btnMatchStock = MakeToolbarButton("Match Stock", false);
        btnMatchStock.Click += (_, __) => MatchStockQuantities();

        var btnQtyOne = MakeToolbarButton("Qty = 1", false);
        btnQtyOne.Click += (_, __) => SetAllQuantities(1);

        _btnAutoGenerate = MakeToolbarButton("✨ Auto-Gen Codes", true);
        _btnAutoGenerate.Click += async (_, __) => await AutoGenerateMissingCodesAsync();

        toolbar.Controls.AddRange(new Control[] { btnSelectAll, btnMatchStock, btnQtyOne, _btnAutoGenerate });

        // DataGridView
        _gridItems = new DataGridView
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(0, 160),
            BackgroundColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            GridColor = AppTheme.BorderDefault,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ColumnHeadersHeight = 34,
            RowTemplate = { Height = 32 }
        };
        _gridItems.EnableHeadersVisualStyles = false;
        _gridItems.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.NavyPrimary;
        _gridItems.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.SecondaryBackground;
        _gridItems.ColumnHeadersDefaultCellStyle.SelectionBackColor = AppTheme.NavyPrimary;
        _gridItems.ColumnHeadersDefaultCellStyle.SelectionForeColor = AppTheme.SecondaryBackground;
        _gridItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _gridItems.DefaultCellStyle.BackColor = AppTheme.BackgroundPanel;
        _gridItems.DefaultCellStyle.ForeColor = AppTheme.TextPrimary;
        _gridItems.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);

        _gridItems.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ColSelect", HeaderText = "Print", FillWeight = 8, MinimumWidth = 38 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColItem", HeaderText = "Product / Variant", ReadOnly = true, FillWeight = 30, MinimumWidth = 100 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColCode", HeaderText = "Barcode / SKU", FillWeight = 25, MinimumWidth = 95 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColPrice", HeaderText = "Price", ReadOnly = false, FillWeight = 13, MinimumWidth = 60 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColDiscPrice", HeaderText = "Disc. Price", Visible = false, FillWeight = 13, MinimumWidth = 65 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColStock", HeaderText = "Stock", ReadOnly = true, FillWeight = 8, MinimumWidth = 42 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColQty", HeaderText = "Qty", FillWeight = 8, MinimumWidth = 42 });

        _gridItems.CurrentCellDirtyStateChanged += (_, __) =>
        {
            if (_gridItems.IsCurrentCellDirty && _gridItems.CurrentCell is DataGridViewCheckBoxCell)
                _gridItems.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _gridItems.CellValueChanged += (_, e) => OnGridCellChanged(e.RowIndex);
        _gridItems.SelectionChanged += (_, __) => RefreshPreview();

        leftPanel.Controls.Add(_gridItems);
        leftPanel.Controls.Add(toolbar);
        leftPanel.Controls.Add(grpOptions);

        // Right: Live Preview Panel with neutral backing canvas so sticker edges stand out
        var grpPreview = new GroupBox
        {
            Text = "Live Sticker Preview",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(14)
        };

        var previewLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        previewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var previewCanvas = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(226, 232, 240),
            Padding = new Padding(16),
            BorderStyle = BorderStyle.FixedSingle
        };

        _picPreview = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent
        };
        previewCanvas.Controls.Add(_picPreview);

        _lblPreviewInfo = new Label
        {
            Text = "Sticker Size: 50 × 25 mm",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            Height = 34,
            AutoEllipsis = true,
            Padding = new Padding(0, 6, 0, 0),
            UseMnemonic = false
        };

        previewLayout.Controls.Add(previewCanvas, 0, 0);
        previewLayout.Controls.Add(_lblPreviewInfo, 0, 1);
        grpPreview.Controls.Add(previewLayout);

        split.Controls.Add(leftPanel, 0, 0);
        split.Controls.Add(grpPreview, 1, 0);

        Controls.Add(split);
        Controls.Add(pnlHeader);
        Controls.Add(pnlFooter);
    }

    private static Button MakeToolbarButton(string text, bool primary)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(90, 32),
            Height = 32,
            Padding = new Padding(10, 0, 10, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 4),
            UseMnemonic = false
        };
        if (primary) AppTheme.StylePrimaryButton(btn);
        else AppTheme.StyleSecondaryButton(btn);
        return btn;
    }

    private async Task LoadSettingsAndPopulateAsync()
    {
        try
        {
            _settings = await _barcodeService.GetLabelSettingsAsync();
            var allSettings = (await _settingService.GetAllAsync())
                .ToDictionary(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase);

            if (allSettings.TryGetValue("BusinessName", out var bn) && !string.IsNullOrWhiteSpace(bn))
                _storeName = bn;
            if (allSettings.TryGetValue("Currency", out var cur) && !string.IsNullOrWhiteSpace(cur))
                _currency = cur;

            _numWidthMm.Value = Math.Clamp(_settings.WidthMm, 20, 150);
            _numHeightMm.Value = Math.Clamp(_settings.HeightMm, 15, 120);
            _numOffsetXmm.Value = (decimal)Math.Clamp(_settings.OffsetXmm, -15f, 15f);
            _numOffsetYmm.Value = (decimal)Math.Clamp(_settings.OffsetYmm, -15f, 15f);
            _numProductFontSize.Value = (decimal)Math.Clamp(_settings.ProductFontSize, 4.5f, 16.0f);
            _numPriceFontSize.Value = (decimal)Math.Clamp(_settings.PriceFontSize, 4.5f, 16.0f);
            _numCodeSizePercent.Value = Math.Clamp(_settings.CodeSizePercent, 40, 100);
            _rdoQr.Checked = _settings.DefaultCodeType == BarcodeCodeType.QrCode;
            _rdoBarcode.Checked = _settings.DefaultCodeType != BarcodeCodeType.QrCode;
            _chkShowStoreName.Checked = _settings.ShowStoreName;
            _chkShowPrice.Checked = _settings.ShowPrice;

            if (!string.IsNullOrWhiteSpace(_settings.PrinterName) && _cmbPrinter.Items.Contains(_settings.PrinterName))
                _cmbPrinter.SelectedItem = _settings.PrinterName;
            else if (_cmbPrinter.Items.Count > 0)
                _cmbPrinter.SelectedIndex = 0;

            PopulateGrid();
            _chkDiscountedPrice.Checked = _settings.ShowDiscountedPrice;
            RefreshPreview();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load label settings: {ex.Message}");
        }
    }

    private void PopulateGrid()
    {
        _gridItems.Rows.Clear();
        foreach (var item in _items)
        {
            string label = string.IsNullOrWhiteSpace(item.VariantLabel)
                ? item.ProductName
                : $"{item.ProductName} ({item.VariantLabel})";

            int idx = _gridItems.Rows.Add(
                item.IsSelected,
                label,
                item.Code,
                item.SellingPrice.ToString("0.##"),
                item.DiscountedPrice.HasValue ? item.DiscountedPrice.Value.ToString("0.##") : "",
                item.CurrentStock,
                item.PrintQuantity);
            _gridItems.Rows[idx].Tag = item;
        }
        UpdateTotalStickers();
    }

    private void ApplyDiscountModeToGrid(bool enableDiscount)
    {
        _isUpdatingCells = true;
        try
        {
            foreach (var item in _items)
            {
                decimal origSale = _originalSellingPrices.TryGetValue(item, out var orig) ? orig : item.SellingPrice;
                if (enableDiscount)
                {
                    item.DiscountedPrice = origSale;
                    item.SellingPrice = origSale * 2m;
                }
                else
                {
                    item.SellingPrice = origSale;
                    item.DiscountedPrice = null;
                }
            }

            if (_gridItems != null)
            {
                foreach (DataGridViewRow row in _gridItems.Rows)
                {
                    if (row.Tag is not LabelPrintItemDto item) continue;
                    row.Cells["ColPrice"].Value = item.SellingPrice.ToString("0.##");
                    row.Cells["ColDiscPrice"].Value = item.DiscountedPrice.HasValue
                        ? item.DiscountedPrice.Value.ToString("0.##")
                        : "";
                }
            }
        }
        finally
        {
            _isUpdatingCells = false;
        }

        if (enableDiscount && (!string.IsNullOrWhiteSpace(_txtBulkPrice?.Text) || !string.IsNullOrWhiteSpace(_txtBulkDiscPrice?.Text)))
        {
            OnBulkPriceTextChanged();
        }
    }

    private void OnBulkPriceTextChanged()
    {
        if (_isUpdatingCells || _gridItems == null) return;

        bool isBulkPriceEmpty = string.IsNullOrWhiteSpace(_txtBulkPrice.Text);
        decimal bulkPrice = 0m;
        bool hasValidBulkPrice = !isBulkPriceEmpty && decimal.TryParse(_txtBulkPrice.Text.Trim(), out bulkPrice) && bulkPrice >= 0;

        bool isBulkDiscEmpty = string.IsNullOrWhiteSpace(_txtBulkDiscPrice.Text);
        decimal bulkDisc = 0m;
        bool hasValidBulkDisc = !isBulkDiscEmpty && decimal.TryParse(_txtBulkDiscPrice.Text.Trim(), out bulkDisc) && bulkDisc > 0;

        _isUpdatingCells = true;
        try
        {
            foreach (DataGridViewRow row in _gridItems.Rows)
            {
                if (row.Tag is not LabelPrintItemDto item || !item.IsSelected) continue;
                decimal origSale = _originalSellingPrices.TryGetValue(item, out var orig) ? orig : item.SellingPrice;

                if (hasValidBulkPrice)
                {
                    item.SellingPrice = bulkPrice;
                }
                else if (isBulkPriceEmpty)
                {
                    item.SellingPrice = _chkDiscountedPrice.Checked ? (origSale * 2m) : origSale;
                }

                if (_chkDiscountedPrice.Checked)
                {
                    if (hasValidBulkDisc && bulkDisc < item.SellingPrice)
                    {
                        item.DiscountedPrice = bulkDisc;
                    }
                    else if (isBulkDiscEmpty)
                    {
                        item.DiscountedPrice = origSale;
                    }
                }

                row.Cells["ColPrice"].Value = item.SellingPrice.ToString("0.##");
                row.Cells["ColDiscPrice"].Value = item.DiscountedPrice.HasValue
                    ? item.DiscountedPrice.Value.ToString("0.##")
                    : "";
            }
        }
        finally
        {
            _isUpdatingCells = false;
        }

        RefreshPreview();
    }

    private void OnGridCellChanged(int rowIndex)
    {
        if (_isUpdatingCells) return;
        if (rowIndex < 0 || rowIndex >= _gridItems.Rows.Count) return;
        var row = _gridItems.Rows[rowIndex];
        if (row.Tag is not LabelPrintItemDto item) return;

        item.IsSelected = Convert.ToBoolean(row.Cells["ColSelect"].Value ?? false);
        item.Code = (row.Cells["ColCode"].Value?.ToString() ?? string.Empty).Trim();

        var priceRaw = row.Cells["ColPrice"].Value?.ToString()?.Trim();
        if (decimal.TryParse(priceRaw, out decimal priceVal) && priceVal >= 0)
        {
            item.SellingPrice = priceVal;
        }
        else
        {
            row.Cells["ColPrice"].Value = item.SellingPrice.ToString("0.##");
        }

        var discRaw = row.Cells["ColDiscPrice"].Value?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(discRaw))
        {
            item.DiscountedPrice = null;
        }
        else if (decimal.TryParse(discRaw, out decimal discVal) && discVal > 0 && discVal < item.SellingPrice)
        {
            item.DiscountedPrice = discVal;
        }
        else
        {
            UIHelper.ShowWarning($"Discounted price must be greater than 0 and less than selling price ({item.SellingPrice:N0}).");
            item.DiscountedPrice = null;
            row.Cells["ColDiscPrice"].Value = "";
        }

        if (int.TryParse(row.Cells["ColQty"].Value?.ToString(), out int qty) && qty >= 0)
            item.PrintQuantity = qty;
        else
            row.Cells["ColQty"].Value = item.PrintQuantity;

        UpdateTotalStickers();
        RefreshPreview();
    }

    private void ApplyBulkPricesToSelected()
    {
        bool hasBulkPrice = !string.IsNullOrWhiteSpace(_txtBulkPrice.Text);
        bool hasBulkDisc = !string.IsNullOrWhiteSpace(_txtBulkDiscPrice.Text);

        if (!hasBulkPrice && !hasBulkDisc)
        {
            UIHelper.ShowWarning("Enter a Price and/or Disc. Price above to apply to selected rows.");
            return;
        }

        decimal bulkPrice = 0m;
        if (hasBulkPrice && (!decimal.TryParse(_txtBulkPrice.Text.Trim(), out bulkPrice) || bulkPrice < 0))
        {
            UIHelper.ShowWarning("Please enter a valid non-negative Price.");
            _txtBulkPrice.Focus();
            return;
        }

        decimal bulkDisc = 0m;
        if (hasBulkDisc && (!decimal.TryParse(_txtBulkDiscPrice.Text.Trim(), out bulkDisc) || bulkDisc <= 0))
        {
            UIHelper.ShowWarning("Please enter a valid positive Discounted Price.");
            _txtBulkDiscPrice.Focus();
            return;
        }

        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            if (row.Tag is not LabelPrintItemDto item || !item.IsSelected) continue;

            if (hasBulkPrice)
            {
                item.SellingPrice = bulkPrice;
                row.Cells["ColPrice"].Value = bulkPrice.ToString("0.##");
            }

            if (hasBulkDisc)
            {
                if (bulkDisc < item.SellingPrice)
                {
                    item.DiscountedPrice = bulkDisc;
                    row.Cells["ColDiscPrice"].Value = bulkDisc.ToString("0.##");
                }
                else
                {
                    UIHelper.ShowWarning($"Discounted price ({bulkDisc:N0}) must be less than Price ({item.SellingPrice:N0}).");
                    return;
                }
            }
        }

        RefreshPreview();
    }

    private void SetAllSelected(bool selected)
    {
        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            row.Cells["ColSelect"].Value = selected;
        }
        UpdateTotalStickers();
    }

    private void MatchStockQuantities()
    {
        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            if (row.Tag is LabelPrintItemDto item)
            {
                int q = Math.Max(0, item.CurrentStock);
                item.PrintQuantity = q;
                item.IsSelected = q > 0;
                row.Cells["ColQty"].Value = q;
                row.Cells["ColSelect"].Value = item.IsSelected;
            }
        }
        UpdateTotalStickers();
    }

    private void SetAllQuantities(int qty)
    {
        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            if (row.Tag is LabelPrintItemDto item)
            {
                item.PrintQuantity = qty;
                row.Cells["ColQty"].Value = qty;
            }
        }
        UpdateTotalStickers();
    }

    private async Task AutoGenerateMissingCodesAsync()
    {
        _btnAutoGenerate.Enabled = false;
        try
        {
            var inFormCodes = _items
                .Select(i => i.Code)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToList();

            int generated = 0;
            foreach (DataGridViewRow row in _gridItems.Rows)
            {
                if (row.Tag is LabelPrintItemDto item && string.IsNullOrWhiteSpace(item.Code))
                {
                    string newCode = await _barcodeService.GenerateUniqueCodeAsync("WWM", inFormCodes);
                    inFormCodes.Add(newCode);
                    item.Code = newCode;
                    row.Cells["ColCode"].Value = newCode;
                    generated++;
                }
            }

            if (generated == 0)
                UIHelper.ShowInfo("All items already have a barcode/SKU.");
            else
            {
                UpdateTotalStickers();
                RefreshPreview();
            }
        }
        finally
        {
            _btnAutoGenerate.Enabled = true;
        }
    }

    private void UpdateTotalStickers()
    {
        int total = _items
            .Where(i => i.IsSelected && i.PrintQuantity > 0 && !string.IsNullOrWhiteSpace(i.Code))
            .Sum(i => i.PrintQuantity);
        _lblTotalStickers.Text = $"Total Stickers: {total}";
    }

    private LabelPrintRequestDto BuildRequest()
    {
        return new LabelPrintRequestDto
        {
            CodeType = _rdoQr.Checked ? BarcodeCodeType.QrCode : BarcodeCodeType.Barcode128,
            StoreName = _storeName,
            Currency = _currency,
            Settings = new LabelSettingsDto
            {
                PrinterName = _cmbPrinter.SelectedItem?.ToString(),
                WidthMm = (int)_numWidthMm.Value,
                HeightMm = (int)_numHeightMm.Value,
                DefaultCodeType = _rdoQr.Checked ? BarcodeCodeType.QrCode : BarcodeCodeType.Barcode128,
                ShowStoreName = _chkShowStoreName.Checked,
                ShowPrice = _chkShowPrice.Checked,
                ShowDiscountedPrice = _chkDiscountedPrice.Checked,
                ProductFontSize = (float)_numProductFontSize.Value,
                PriceFontSize = (float)_numPriceFontSize.Value,
                CodeSizePercent = (int)_numCodeSizePercent.Value,
                OffsetXmm = (float)_numOffsetXmm.Value,
                OffsetYmm = (float)_numOffsetYmm.Value
            },
            Items = _items
        };
    }

    private void RefreshPreview()
    {
        try
        {
            int wMm = (int)_numWidthMm.Value;
            int hMm = (int)_numHeightMm.Value;
            string mode = _rdoQr.Checked ? "QR Code" : "Barcode (Code 128)";

            LabelPrintItemDto? target = _gridItems.CurrentRow?.Tag as LabelPrintItemDto
                ?? _items.FirstOrDefault(i => i.IsSelected && !string.IsNullOrWhiteSpace(i.Code))
                ?? _items.FirstOrDefault();

            if (target == null)
            {
                _picPreview.Image?.Dispose();
                _picPreview.Image = null;
                _lblPreviewInfo.Text = $"Sticker: {wMm} × {hMm} mm  |  {mode}";
                return;
            }

            bool isSampleCode = string.IsNullOrWhiteSpace(target.Code);
            var previewItem = new LabelPrintItemDto
            {
                ProductName = target.ProductName,
                VariantLabel = target.VariantLabel,
                Code = isSampleCode ? "WWM-SAMPLE01" : target.Code,
                SellingPrice = target.SellingPrice,
                DiscountedPrice = target.DiscountedPrice ?? (_chkDiscountedPrice.Checked && target.SellingPrice > 0 ? Math.Round(target.SellingPrice * 0.8m, 0) : null),
                CurrentStock = target.CurrentStock,
                PrintQuantity = 1,
                IsSelected = true
            };

            _lblPreviewInfo.Text = isSampleCode
                ? $"Sticker: {wMm} × {hMm} mm  |  Sample preview (click 'Auto-Gen Missing Codes' to assign)"
                : $"Sticker: {wMm} × {hMm} mm  |  {mode}  |  Code: {target.Code}";

            var printer = new LabelPrinter(BuildRequest(), _barcodeService);
            var bmp = printer.RenderPreviewBitmap(previewItem, scale: 3);

            // Draw a crisp 1px border around the sticker bitmap so its exact dimensions are clear
            using (var g = Graphics.FromImage(bmp))
            using (var pen = new Pen(Color.FromArgb(148, 163, 184), 2f))
            {
                g.DrawRectangle(pen, 1, 1, bmp.Width - 2, bmp.Height - 2);
            }

            var old = _picPreview.Image;
            _picPreview.Image = bmp;
            old?.Dispose();
        }
        catch
        {
            // Ignore transient preview errors while typing
        }
    }

    private void ExecutePrint(bool preview)
    {
        var missingCodeItems = _items.Where(i => i.IsSelected && i.PrintQuantity > 0 && string.IsNullOrWhiteSpace(i.Code)).ToList();
        if (missingCodeItems.Count > 0)
        {
            UIHelper.ShowWarning("Some selected items have no Barcode/SKU. Click 'Auto-Gen Missing Codes' or enter codes manually.");
            return;
        }

        var request = BuildRequest();
        var printer = new LabelPrinter(request, _barcodeService);
        printer.Print(preview: preview);
    }
}
