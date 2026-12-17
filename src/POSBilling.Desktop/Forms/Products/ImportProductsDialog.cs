using System;
using System.Collections.Generic;
using System.Drawing;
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
    private readonly List<CategoryDto> _categories;
    private readonly int? _currentUserId;

    private TextBox _txtFilePath = null!;
    private TextBox _txtSearch = null!;
    private ComboBox _cmbWorksheet = null!;
    private NumericUpDown _numTransport = null!;
    private NumericUpDown _numProfit = null!;
    private CheckBox _chkAutoCalcSale = null!;
    private ComboBox _cmbDuplicateMode = null!;
    private CheckBox _chkCreateCategories = null!;
    private ComboBox _cmbFallbackCategory = null!;
    private Label _lblFormulaBanner = null!;
    private Label _lblSummary = null!;
    private DataGridView _gridPreview = null!;
    private Button _btnImport = null!;

    private List<ExcelProductImportRow> _rows = new();
    private readonly HashSet<ExcelProductImportRow> _includedRows = new();
    private bool _isUpdatingGrid;
    private bool _isSwitchingSheet;

    public ImportProductsDialog(
        IProductService productService,
        List<CategoryDto> categories,
        int? currentUserId = null)
    {
        _productService = productService;
        _categories = categories;
        _currentUserId = currentUserId;

        InitializeComponent();
        UpdateFormulaBanner();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Import Products from Excel / CSV";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1240, 780);
        MinimumSize = new Size(1060, 650);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        FormBorderStyle = FormBorderStyle.Sizable;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(16),
            BackColor = AppTheme.BackgroundDark
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));  // 0: Header
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 1: File & Sheet picker bar
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118F)); // 2: Transport & Profit controls
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));  // 3: Formula banner
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));  // 4: Search bar
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // 5: Preview grid
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 6: Footer actions

        // 0. Header
        var pnlHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 4)
        };
        pnlHeader.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        pnlHeader.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));

        var lblTitle = new Label
        {
            Text = "📥 Bulk Import Products from Excel / CSV",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var lblSub = new Label
        {
            Text = "Upload your product sheet, enter Transport Charges & Profit, verify calculated prices below, then import.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        pnlHeader.Controls.Add(lblTitle, 0, 0);
        pnlHeader.Controls.Add(lblSub, 0, 1);

        // 1. File & Sheet Picker Bar
        var pnlFile = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(8, 6, 8, 6),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 195F)); // Browse btn
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));  // File path
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72F));  // "Sheet:" label
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175F)); // Sheet dropdown
        pnlFile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 215F)); // Sample template btn

        var btnBrowse = new Button { Text = "📂 Browse Excel", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 2) };
        AppTheme.StylePrimaryButton(btnBrowse);
        btnBrowse.Click += (s, e) => BrowseAndLoadFile();

        _txtFilePath = new TextBox
        {
            ReadOnly = true,
            PlaceholderText = "Select a .xlsx, .xlsm, or .csv file...",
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

        var btnTemplate = new Button { Text = "📄 Sample Template", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 2) };
        AppTheme.StyleSecondaryButton(btnTemplate);
        btnTemplate.Click += (s, e) => DownloadTemplate();

        pnlFile.Controls.Add(btnBrowse, 0, 0);
        pnlFile.Controls.Add(_txtFilePath, 1, 0);
        pnlFile.Controls.Add(lblSheet, 2, 0);
        pnlFile.Controls.Add(_cmbWorksheet, 3, 0);
        pnlFile.Controls.Add(btnTemplate, 4, 0);

        // 2. Pricing & Import Options Card (TableLayoutPanel prevents any DPI overlap)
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
        pnlOptions.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F)); // Labels
        pnlOptions.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F)); // Inputs
        pnlOptions.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F)); // Checkboxes

        var lblTransport = new Label { Text = "Transport Charges (PKR):", Font = AppTheme.FontBodyBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
        var lblProfit = new Label { Text = "Profit Added (PKR / item):", Font = AppTheme.FontBodyBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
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
            Text = "Auto-create missing categories found in sheet",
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
        pnlOptions.SetColumnSpan(_chkCreateCategories, 2);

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

        // 4. Preview DataGrid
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

        _gridPreview.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Include", HeaderText = "✓", FillWeight = 32 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "RowNum", HeaderText = "Row", FillWeight = 42, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 95, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Product Name", FillWeight = 165 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 105 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Unit", HeaderText = "Unit", FillWeight = 55 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "SheetPurchase", HeaderText = "Sheet Purch.", FillWeight = 85 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "FinalPurchase", HeaderText = "Final Purch.", FillWeight = 88, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "SalePrice", HeaderText = "Sale Price", FillWeight = 85, ReadOnly = true });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Stock", HeaderText = "Stock", FillWeight = 55 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Barcode", HeaderText = "Barcode / SKU", FillWeight = 105 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Size", HeaderText = "Size", FillWeight = 55 });
        _gridPreview.Columns.Add(new DataGridViewTextBoxColumn { Name = "Color", HeaderText = "Color", FillWeight = 65 });

        _gridPreview.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (_gridPreview.IsCurrentCellDirty && _gridPreview.CurrentCell is DataGridViewCheckBoxCell)
                _gridPreview.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _gridPreview.CellValueChanged += GridPreview_CellValueChanged;

        // 5. Footer
        var pnlFooter = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0, 8, 0, 0)
        };
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        pnlFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230F));

        _lblSummary = new Label
        {
            Text = "No file loaded yet.",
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
        AppTheme.StylePrimaryButton(_btnImport);
        _btnImport.Click += async (s, e) => await ExecuteImportAsync();

        pnlFooter.Controls.Add(_lblSummary, 0, 0);
        pnlFooter.Controls.Add(btnCancel, 1, 0);
        pnlFooter.Controls.Add(_btnImport, 2, 0);

        // 4. Search Bar
        var pnlSearch = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(8, 5, 8, 5),
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95F));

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

        var btnClearSearch = new Button
        {
            Text = "✕ Clear",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 1, 0, 1)
        };
        AppTheme.StyleSecondaryButton(btnClearSearch);
        btnClearSearch.Click += (s, e) => { _txtSearch.Text = ""; _txtSearch.Focus(); };

        pnlSearch.Controls.Add(lblSearch, 0, 0);
        pnlSearch.Controls.Add(_txtSearch, 1, 0);
        pnlSearch.Controls.Add(btnClearSearch, 2, 0);

        root.Controls.Add(pnlHeader, 0, 0);
        root.Controls.Add(pnlFile, 0, 1);
        root.Controls.Add(pnlOptions, 0, 2);
        root.Controls.Add(pnlFormula, 0, 3);
        root.Controls.Add(pnlSearch, 0, 4);
        root.Controls.Add(_gridPreview, 0, 5);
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

            string status = row.IsValid
                ? (row.MergedCount > 1 ? $"Ready (Merged {row.MergedCount}x)" : "Ready")
                : row.ValidationError!;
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
        }

        _isUpdatingGrid = false;
        UpdateFormulaBanner();
        UpdateSummary();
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
        gridRow.Cells["Status"].Value = row.IsValid ? "Ready" : row.ValidationError;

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
            $"Formula: Final Purchase = Sheet Purchase + {transport:N0}  |  " +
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
            ? "No file loaded yet."
            : (showing == total
                ? $"Loaded Rows: {total}   |   Selected for Import: {selected}   |   Errors: {errors}"
                : $"Showing: {showing} of {total}   |   Selected for Import: {selected}   |   Errors: {errors}");
        _btnImport.Enabled = selected > 0;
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
