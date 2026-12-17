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
    private readonly List<CategoryDto> _categories;
    private readonly int? _currentUserId;

    private TextBox _txtFilePath = null!;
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
    private bool _isUpdatingGrid;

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
        Size = new Size(1180, 740);
        MinimumSize = new Size(980, 620);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        FormBorderStyle = FormBorderStyle.Sizable;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(16),
            BackColor = AppTheme.BackgroundDark
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 0: Header
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 1: File picker bar
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 114F)); // 2: Transport & Profit controls
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));  // 3: Formula banner
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // 4: Preview grid
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 5: Footer actions

        // 0. Header
        var pnlHeader = new Panel { Dock = DockStyle.Fill };
        var lblTitle = new Label
        {
            Text = "📥 Bulk Import Products from Excel / CSV",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSub = new Label
        {
            Text = "Upload your product sheet, enter Transport Charges & Profit, verify calculated prices below, then import.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 26),
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSub);

        // 1. File Picker Bar
        var pnlFile = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(10, 8, 10, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        var btnBrowse = new Button { Text = "📂 Browse Excel / CSV", Width = 175, Height = 32, Location = new Point(10, 6) };
        AppTheme.StylePrimaryButton(btnBrowse);
        btnBrowse.Click += (s, e) => BrowseAndLoadFile();

        _txtFilePath = new TextBox
        {
            ReadOnly = true,
            PlaceholderText = "Select a .xlsx, .xlsm, or .csv file...",
            Location = new Point(195, 9),
            Width = 710,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = AppTheme.FontBody
        };

        var btnTemplate = new Button
        {
            Text = "📄 Sample Excel Template",
            Width = 195,
            Height = 32,
            Location = new Point(920, 6),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        AppTheme.StyleSecondaryButton(btnTemplate);
        btnTemplate.Click += (s, e) => DownloadTemplate();

        pnlFile.Controls.Add(btnBrowse);
        pnlFile.Controls.Add(_txtFilePath);
        pnlFile.Controls.Add(btnTemplate);

        // 2. Pricing & Import Options Card
        var pnlOptions = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 6)
        };

        var lblTransport = new Label
        {
            Text = "Transport Charges (PKR / item):",
            Font = AppTheme.FontBodyBold,
            Location = new Point(12, 12),
            AutoSize = true
        };
        _numTransport = new NumericUpDown
        {
            Location = new Point(12, 34),
            Width = 195,
            Maximum = 10000000,
            DecimalPlaces = 2,
            ThousandsSeparator = true,
            Value = 0,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary
        };
        _numTransport.ValueChanged += (s, e) => RecalculatePreviewPrices();

        var lblProfit = new Label
        {
            Text = "Profit Added (PKR / item):",
            Font = AppTheme.FontBodyBold,
            Location = new Point(235, 12),
            AutoSize = true
        };
        _numProfit = new NumericUpDown
        {
            Location = new Point(235, 34),
            Width = 195,
            Maximum = 10000000,
            DecimalPlaces = 2,
            ThousandsSeparator = true,
            Value = 0,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary
        };
        _numProfit.ValueChanged += (s, e) => RecalculatePreviewPrices();

        _chkAutoCalcSale = new CheckBox
        {
            Text = "Auto-calculate Sale Price = (Purchase + Transport) + Profit",
            Checked = true,
            Location = new Point(12, 74),
            AutoSize = true,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextPrimary
        };
        _chkAutoCalcSale.CheckedChanged += (s, e) => RecalculatePreviewPrices();

        var lblDup = new Label
        {
            Text = "If Product Already Exists:",
            Font = AppTheme.FontBodyBold,
            Location = new Point(460, 12),
            AutoSize = true
        };
        _cmbDuplicateMode = new ComboBox
        {
            Location = new Point(460, 34),
            Width = 240,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary
        };
        _cmbDuplicateMode.Items.Add("Skip Existing Products");
        _cmbDuplicateMode.Items.Add("Update Price & Add Stock");
        _cmbDuplicateMode.SelectedIndex = 0;

        var lblFallbackCat = new Label
        {
            Text = "Default Category (if blank in sheet):",
            Font = AppTheme.FontBodyBold,
            Location = new Point(730, 12),
            AutoSize = true
        };
        _cmbFallbackCategory = new ComboBox
        {
            Location = new Point(730, 34),
            Width = 250,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary
        };
        foreach (var c in _categories)
        {
            _cmbFallbackCategory.Items.Add(c);
        }
        _cmbFallbackCategory.DisplayMember = nameof(CategoryDto.Name);
        if (_cmbFallbackCategory.Items.Count > 0)
            _cmbFallbackCategory.SelectedIndex = 0;

        _chkCreateCategories = new CheckBox
        {
            Text = "Auto-create missing categories found in sheet",
            Checked = true,
            Location = new Point(460, 74),
            AutoSize = true,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextPrimary
        };

        pnlOptions.Controls.AddRange(new Control[]
        {
            lblTransport, _numTransport,
            lblProfit, _numProfit,
            _chkAutoCalcSale,
            lblDup, _cmbDuplicateMode,
            lblFallbackCat, _cmbFallbackCategory,
            _chkCreateCategories
        });

        // 3. Formula Banner
        var pnlFormula = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(240, 249, 255),
            Padding = new Padding(10, 6, 10, 6),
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
        var pnlFooter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };
        _lblSummary = new Label
        {
            Text = "No file loaded yet.",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 14),
            AutoSize = true
        };

        var btnCancel = new Button
        {
            Text = "Cancel",
            Width = 110,
            Height = 36,
            Location = new Point(800, 6),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        _btnImport = new Button
        {
            Text = "✅ Import Selected Products",
            Width = 220,
            Height = 36,
            Location = new Point(920, 6),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Enabled = false
        };
        AppTheme.StylePrimaryButton(_btnImport);
        _btnImport.Click += async (s, e) => await ExecuteImportAsync();

        pnlFooter.Controls.Add(_lblSummary);
        pnlFooter.Controls.Add(btnCancel);
        pnlFooter.Controls.Add(_btnImport);

        root.Controls.Add(pnlHeader, 0, 0);
        root.Controls.Add(pnlFile, 0, 1);
        root.Controls.Add(pnlOptions, 0, 2);
        root.Controls.Add(pnlFormula, 0, 3);
        root.Controls.Add(_gridPreview, 0, 4);
        root.Controls.Add(pnlFooter, 0, 5);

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
            _rows = ExcelProductImportService.ParseFile(ofd.FileName);
            PopulateGrid();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to read file: {ex.Message}");
        }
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

        foreach (var row in _rows)
        {
            decimal finalPurchase = ExcelProductImportService.CalculateFinalPurchasePrice(row.SheetPurchasePrice, transport);
            decimal finalSale = ExcelProductImportService.CalculateSalePrice(finalPurchase, profit, row.SheetSellingPrice, autoCalcSale);

            string status = row.IsValid ? "Ready" : row.ValidationError!;
            int idx = _gridPreview.Rows.Add(
                row.IsValid,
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
        int total = _gridPreview.Rows.Count;
        int selected = 0;
        int errors = 0;

        foreach (DataGridViewRow r in _gridPreview.Rows)
        {
            if (r.Tag is ExcelProductImportRow row && !row.IsValid)
                errors++;
            if (r.Cells["Include"].Value is bool isChecked && isChecked)
                selected++;
        }

        _lblSummary.Text = total == 0
            ? "No file loaded yet."
            : $"Loaded Rows: {total}   |   Selected for Import: {selected}   |   Errors: {errors}";
        _btnImport.Enabled = selected > 0;
    }

    private async Task ExecuteImportAsync()
    {
        var selectedRows = new List<ExcelProductImportRow>();
        foreach (DataGridViewRow gridRow in _gridPreview.Rows)
        {
            if (gridRow.Cells["Include"].Value is bool isChecked && isChecked && gridRow.Tag is ExcelProductImportRow row)
            {
                selectedRows.Add(row);
            }
        }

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
