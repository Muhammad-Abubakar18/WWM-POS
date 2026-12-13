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
    private CheckBox _chkShowStoreName = null!;
    private CheckBox _chkShowPrice = null!;
    private DataGridView _gridItems = null!;
    private PictureBox _picPreview = null!;
    private Label _lblTotalStickers = null!;
    private Button _btnAutoGenerate = null!;
    private Button _btnPreview = null!;
    private Button _btnPrint = null!;

    private string _storeName = AppConstants.AppName;
    private string _currency = AppConstants.DefaultCurrency;
    private LabelSettingsDto _settings = new();

    public IReadOnlyList<LabelPrintItemDto> Items => _items;

    public BarcodePrintDialog(
        IBarcodeGeneratorService barcodeService,
        ISettingService settingService,
        List<LabelPrintItemDto> items)
    {
        _barcodeService = barcodeService ?? throw new ArgumentNullException(nameof(barcodeService));
        _settingService = settingService ?? throw new ArgumentNullException(nameof(settingService));
        _items = items ?? throw new ArgumentNullException(nameof(items));

        InitializeComponent();
        Load += async (_, __) => await LoadSettingsAndPopulateAsync();
    }

    private void InitializeComponent()
    {
        Text = "Generate & Print Barcode / QR Labels";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(940, 640);
        MinimumSize = new Size(860, 560);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 10, 20, 10)
        };
        pnlHeader.Controls.Add(new Label
        {
            Text = "🏷 Barcode & QR Label Generator",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(18, 8),
            AutoSize = true
        });
        pnlHeader.Controls.Add(new Label
        {
            Text = "Choose Barcode (Code 128) or QR Code, set quantities per product/variant, and print.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(20, 36),
            AutoSize = true
        });

        var pnlFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 10, 20, 10)
        };

        _lblTotalStickers = new Label
        {
            Text = "Total Stickers: 0",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(20, 19),
            AutoSize = true
        };
        pnlFooter.Controls.Add(_lblTotalStickers);

        var footerFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Height = 40
        };

        _btnPrint = new Button { Text = "🖨 Print Labels", Width = 150, Height = 38, Cursor = Cursors.Hand };
        AppTheme.StylePrimaryButton(_btnPrint);
        _btnPrint.Click += (_, __) => ExecutePrint(preview: false);

        _btnPreview = new Button { Text = "👁 Print Preview", Width = 140, Height = 38, Cursor = Cursors.Hand, Margin = new Padding(0, 0, 10, 0) };
        AppTheme.StyleSecondaryButton(_btnPreview);
        _btnPreview.Click += (_, __) => ExecutePrint(preview: true);

        var btnClose = new Button { Text = "Close", Width = 95, Height = 38, Cursor = Cursors.Hand, Margin = new Padding(0, 0, 10, 0) };
        AppTheme.StyleSecondaryButton(btnClose);
        btnClose.Click += (_, __) => Close();

        footerFlow.Controls.Add(_btnPrint);
        footerFlow.Controls.Add(_btnPreview);
        footerFlow.Controls.Add(btnClose);
        pnlFooter.Controls.Add(footerFlow);

        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(16)
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64f));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));

        // Left: Options + Grid
        var leftPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1
        };
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 118f));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var grpOptions = new GroupBox
        {
            Text = "Label Format & Printer",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(10)
        };

        _rdoBarcode = new RadioButton { Text = "Barcode (Code 128)", Location = new Point(14, 24), AutoSize = true, Checked = true, ForeColor = AppTheme.TextPrimary };
        _rdoQr = new RadioButton { Text = "QR Code", Location = new Point(175, 24), AutoSize = true, ForeColor = AppTheme.TextPrimary };
        _rdoBarcode.CheckedChanged += (_, __) => RefreshPreview();
        _rdoQr.CheckedChanged += (_, __) => RefreshPreview();

        _chkShowStoreName = new CheckBox { Text = "Store Name", Location = new Point(280, 24), AutoSize = true, Checked = true, ForeColor = AppTheme.TextPrimary };
        _chkShowPrice = new CheckBox { Text = "Price", Location = new Point(390, 24), AutoSize = true, Checked = true, ForeColor = AppTheme.TextPrimary };
        _chkShowStoreName.CheckedChanged += (_, __) => RefreshPreview();
        _chkShowPrice.CheckedChanged += (_, __) => RefreshPreview();

        grpOptions.Controls.Add(new Label { Text = "Printer:", Location = new Point(14, 56), AutoSize = true, ForeColor = AppTheme.TextSecondary });
        _cmbPrinter = new ComboBox
        {
            Location = new Point(72, 52),
            Width = 230,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary
        };
        try
        {
            foreach (string p in PrinterSettings.InstalledPrinters)
                _cmbPrinter.Items.Add(p);
        }
        catch { }

        grpOptions.Controls.Add(new Label { Text = "W (mm):", Location = new Point(312, 56), AutoSize = true, ForeColor = AppTheme.TextSecondary });
        _numWidthMm = new NumericUpDown { Location = new Point(368, 53), Width = 54, Minimum = 20, Maximum = 150, Value = 50 };
        grpOptions.Controls.Add(new Label { Text = "H (mm):", Location = new Point(428, 56), AutoSize = true, ForeColor = AppTheme.TextSecondary });
        _numHeightMm = new NumericUpDown { Location = new Point(482, 53), Width = 54, Minimum = 15, Maximum = 120, Value = 25 };

        _numWidthMm.ValueChanged += (_, __) => RefreshPreview();
        _numHeightMm.ValueChanged += (_, __) => RefreshPreview();

        grpOptions.Controls.AddRange(new Control[]
        {
            _rdoBarcode, _rdoQr, _chkShowStoreName, _chkShowPrice,
            _cmbPrinter, _numWidthMm, _numHeightMm
        });

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnSelectAll = new Button { Text = "Select All", Width = 85, Height = 28, Cursor = Cursors.Hand };
        AppTheme.StyleSecondaryButton(btnSelectAll);
        btnSelectAll.Click += (_, __) => SetAllSelected(true);

        var btnMatchStock = new Button { Text = "Match Stock Qty", Width = 120, Height = 28, Cursor = Cursors.Hand };
        AppTheme.StyleSecondaryButton(btnMatchStock);
        btnMatchStock.Click += (_, __) => MatchStockQuantities();

        var btnQtyOne = new Button { Text = "All Qty = 1", Width = 90, Height = 28, Cursor = Cursors.Hand };
        AppTheme.StyleSecondaryButton(btnQtyOne);
        btnQtyOne.Click += (_, __) => SetAllQuantities(1);

        _btnAutoGenerate = new Button { Text = "✨ Auto-Gen Missing Codes", Width = 175, Height = 28, Cursor = Cursors.Hand };
        AppTheme.StylePrimaryButton(_btnAutoGenerate);
        _btnAutoGenerate.Click += async (_, __) => await AutoGenerateMissingCodesAsync();

        toolbar.Controls.AddRange(new Control[] { btnSelectAll, btnMatchStock, btnQtyOne, _btnAutoGenerate });

        _gridItems = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            GridColor = AppTheme.BorderDefault,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        _gridItems.EnableHeadersVisualStyles = false;
        _gridItems.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.BackgroundDark;
        _gridItems.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextPrimary;
        _gridItems.DefaultCellStyle.BackColor = AppTheme.BackgroundPanel;
        _gridItems.DefaultCellStyle.ForeColor = AppTheme.TextPrimary;

        _gridItems.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ColSelect", HeaderText = "Print", FillWeight = 10 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColItem", HeaderText = "Product / Variant", ReadOnly = true, FillWeight = 32 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColCode", HeaderText = "Barcode / SKU", FillWeight = 28 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColPrice", HeaderText = "Price", ReadOnly = true, FillWeight = 14 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColStock", HeaderText = "Stock", ReadOnly = true, FillWeight = 10 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColQty", HeaderText = "Qty", FillWeight = 12 });

        _gridItems.CurrentCellDirtyStateChanged += (_, __) =>
        {
            if (_gridItems.IsCurrentCellDirty && _gridItems.CurrentCell is DataGridViewCheckBoxCell)
                _gridItems.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _gridItems.CellValueChanged += (_, e) => OnGridCellChanged(e.RowIndex);
        _gridItems.SelectionChanged += (_, __) => RefreshPreview();

        leftPanel.Controls.Add(grpOptions, 0, 0);
        leftPanel.Controls.Add(toolbar, 0, 1);
        leftPanel.Controls.Add(_gridItems, 0, 2);

        // Right: Live Preview
        var grpPreview = new GroupBox
        {
            Text = "Live Sticker Preview",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(12)
        };
        _picPreview = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle
        };
        grpPreview.Controls.Add(_picPreview);

        split.Controls.Add(leftPanel, 0, 0);
        split.Controls.Add(grpPreview, 1, 0);

        Controls.Add(split);
        Controls.Add(pnlHeader);
        Controls.Add(pnlFooter);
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
            _rdoQr.Checked = _settings.DefaultCodeType == BarcodeCodeType.QrCode;
            _rdoBarcode.Checked = _settings.DefaultCodeType != BarcodeCodeType.QrCode;
            _chkShowStoreName.Checked = _settings.ShowStoreName;
            _chkShowPrice.Checked = _settings.ShowPrice;

            if (!string.IsNullOrWhiteSpace(_settings.PrinterName) && _cmbPrinter.Items.Contains(_settings.PrinterName))
                _cmbPrinter.SelectedItem = _settings.PrinterName;
            else if (_cmbPrinter.Items.Count > 0)
                _cmbPrinter.SelectedIndex = 0;

            PopulateGrid();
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
                $"{_currency} {item.SellingPrice:N0}",
                item.CurrentStock,
                item.PrintQuantity);
            _gridItems.Rows[idx].Tag = item;
        }
        UpdateTotalStickers();
    }

    private void OnGridCellChanged(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _gridItems.Rows.Count) return;
        var row = _gridItems.Rows[rowIndex];
        if (row.Tag is not LabelPrintItemDto item) return;

        item.IsSelected = Convert.ToBoolean(row.Cells["ColSelect"].Value ?? false);
        item.Code = (row.Cells["ColCode"].Value?.ToString() ?? string.Empty).Trim();

        if (int.TryParse(row.Cells["ColQty"].Value?.ToString(), out int qty) && qty >= 0)
            item.PrintQuantity = qty;
        else
            row.Cells["ColQty"].Value = item.PrintQuantity;

        UpdateTotalStickers();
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
                    string newCode = await _barcodeService.GenerateUniqueCodeAsync("HS", inFormCodes);
                    inFormCodes.Add(newCode);
                    item.Code = newCode;
                    row.Cells["ColCode"].Value = newCode;
                    generated++;
                }
            }

            if (generated == 0)
                UIHelper.ShowInfo("All items already have a barcode/SKU.");
            else
                RefreshPreview();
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
                ShowPrice = _chkShowPrice.Checked
            },
            Items = _items
        };
    }

    private void RefreshPreview()
    {
        try
        {
            LabelPrintItemDto? target = _gridItems.CurrentRow?.Tag as LabelPrintItemDto
                ?? _items.FirstOrDefault(i => i.IsSelected && !string.IsNullOrWhiteSpace(i.Code))
                ?? _items.FirstOrDefault();

            if (target == null || string.IsNullOrWhiteSpace(target.Code))
            {
                _picPreview.Image?.Dispose();
                _picPreview.Image = null;
                return;
            }

            var printer = new LabelPrinter(BuildRequest(), _barcodeService);
            var bmp = printer.RenderPreviewBitmap(target, scale: 3);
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
