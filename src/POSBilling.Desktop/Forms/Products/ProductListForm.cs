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

namespace POSBilling.Desktop.Forms.Products;

public sealed class ProductListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IProductService _productService;
    private readonly ICategoryService _categoryService;

    private TextBox _txtSearch = null!;
    private ComboBox _cmbCategoryFilter = null!;
    private ComboBox _cmbStockFilter = null!;
    private ComboBox _cmbStatusFilter = null!;
    private DataGridView _gridProducts = null!;
    private Label _lblTotalProducts = null!;
    private Label _lblActiveProducts = null!;
    private Label _lblTotalValuation = null!;
    private Label _lblLowStockCount = null!;
    private Button _btnRestore = null!;
    private Button _btnDelete = null!;
    private Button _btnHardDelete = null!;
    private List<ProductDto> _allProducts = new();
    private List<CategoryDto> _categories = new();
    private bool _isLoading = false;

    public ProductListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _productService = serviceProvider.GetRequiredService<IProductService>();
        _categoryService = serviceProvider.GetRequiredService<ICategoryService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Product Catalog Management";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1260, 760);
        MinimumSize = new Size(1080, 660);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 70F)); // Row 1: KPI Stats (4 Cards)
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F)); // Row 2: Filter Toolbar
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 3: DataGrid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 4: Action Buttons

        // ── 1. Header Panel ──────────────────────────────────────────
        var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "Product Catalog & Inventory Management",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Search products, filter by category/low stock/variants, manage stock alerts, barcodes, and retail pricing.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 26),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. KPI Stat Cards Row (4 Columns, 25% each) ──────────────
        var pnlStatsTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlStatsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlStatsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlStatsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlStatsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        pnlStatsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _lblTotalProducts = new Label();
        var cardTotal = BuildStatCard("Total Products", "📦", AppTheme.AccentPrimary, _lblTotalProducts);

        _lblActiveProducts = new Label();
        var cardActive = BuildStatCard("Active SKUs", "✓", AppTheme.AccentSuccess, _lblActiveProducts);

        _lblTotalValuation = new Label();
        var cardValuation = BuildStatCard("Stock Valuation", "₨", Color.FromArgb(234, 88, 12), _lblTotalValuation);

        _lblLowStockCount = new Label();
        var cardLowStock = BuildStatCard("Low Stock Alerts", "⚠️", Color.FromArgb(239, 68, 68), _lblLowStockCount);
        cardLowStock.Cursor = Cursors.Hand;
        cardLowStock.Click += (_, __) =>
        {
            _cmbStockFilter.SelectedIndex = _cmbStockFilter.SelectedIndex == 3 ? 0 : 3;
        };
        _lblLowStockCount.Cursor = Cursors.Hand;
        _lblLowStockCount.Click += (_, __) =>
        {
            _cmbStockFilter.SelectedIndex = _cmbStockFilter.SelectedIndex == 3 ? 0 : 3;
        };

        pnlStatsTable.Controls.Add(cardTotal, 0, 0);
        pnlStatsTable.Controls.Add(cardActive, 1, 0);
        pnlStatsTable.Controls.Add(cardValuation, 2, 0);
        pnlStatsTable.Controls.Add(cardLowStock, 3, 0);

        // ── 3. Filter Toolbar Row ────────────────────────────────────
        var pnlFilterBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = false,
            Height = 48,
            Margin = new Padding(0, 0, 0, 4)
        };

        _txtSearch = new TextBox { Width = 200, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search product / variant");
        pnlSearch.Width = 200;
        pnlSearch.Height = 44;
        _txtSearch.TextChanged += (s, e) => FilterProducts();

        var pnlCat = new Panel { Width = 160, Height = 46, Margin = new Padding(8, 0, 0, 0) };
        var lblCat = new Label { Text = "Category", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbCategoryFilter = new ComboBox
        {
            Location = new Point(0, 18),
            Width = 160,
            DropDownWidth = 180,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody
        };
        _cmbCategoryFilter.SelectedIndexChanged += (s, e) => FilterProducts();
        pnlCat.Controls.Add(lblCat);
        pnlCat.Controls.Add(_cmbCategoryFilter);

        var pnlStock = new Panel { Width = 220, Height = 46, Margin = new Padding(8, 0, 0, 0) };
        var lblStock = new Label { Text = "Stock & Variants", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbStockFilter = new ComboBox
        {
            Location = new Point(0, 18),
            Width = 220,
            DropDownWidth = 260,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody
        };
        _cmbStockFilter.Items.AddRange(new object[]
        {
            "All Stock Levels",
            "⚠️ Low Stock Products",
            "🚨 Low Variant Stock",
            "⚠️ Any Low Stock (All)",
            "❌ Out of Stock (0 Stock)",
            "📦 In Stock Only (> 0)"
        });
        _cmbStockFilter.SelectedIndex = 0;
        _cmbStockFilter.SelectedIndexChanged += (s, e) => FilterProducts();
        pnlStock.Controls.Add(lblStock);
        pnlStock.Controls.Add(_cmbStockFilter);

        var pnlStatus = new Panel { Width = 140, Height = 46, Margin = new Padding(8, 0, 0, 0) };
        var lblStatus = new Label { Text = "Status", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbStatusFilter = new ComboBox
        {
            Location = new Point(0, 18),
            Width = 140,
            DropDownWidth = 160,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody
        };
        _cmbStatusFilter.Items.AddRange(new object[] { "All Statuses", "Active Only", "Inactive / Deleted" });
        _cmbStatusFilter.SelectedIndex = 0;
        _cmbStatusFilter.SelectedIndexChanged += (s, e) => FilterProducts();
        pnlStatus.Controls.Add(lblStatus);
        pnlStatus.Controls.Add(_cmbStatusFilter);

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 95, Height = 30, Margin = new Padding(8, 16, 0, 0) };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadProductsAsync();

        pnlFilterBar.Controls.Add(pnlSearch);
        pnlFilterBar.Controls.Add(pnlCat);
        pnlFilterBar.Controls.Add(pnlStock);
        pnlFilterBar.Controls.Add(pnlStatus);
        pnlFilterBar.Controls.Add(btnRefresh);

        // ── 4. DataGridView ──────────────────────────────────────────
        _gridProducts = new DataGridView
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
            RowTemplate = { Height = 40 },
            ColumnHeadersHeight = 40,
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

        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 40, Visible = false });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Product Name", FillWeight = 180 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Barcode", HeaderText = "Barcode", FillWeight = 110 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 120 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Brand", HeaderText = "Brand", FillWeight = 100 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "SizeColor", HeaderText = "Size / Color", FillWeight = 115 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sport", HeaderText = "Sport", FillWeight = 90 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "PurchasePrice", HeaderText = "Purchase Price", FillWeight = 110 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "SellingPrice", HeaderText = "Selling Price", FillWeight = 110 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Stock", HeaderText = "Stock", FillWeight = 85 });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 75 });

        _gridProducts.CellFormatting += Grid_CellFormatting;
        _gridProducts.CellDoubleClick += async (s, e) => await EditSelectedAsync();
        _gridProducts.SelectionChanged += Grid_SelectionChanged;

        // ── 5. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Product", Width = 140, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += async (s, e) => await OpenEditorAsync();

        var btnImportExcel = new Button { Text = "📥 Import Excel / Bill", Width = 170, Height = 38 };
        AppTheme.StyleSecondaryButton(btnImportExcel);
        btnImportExcel.Click += async (s, e) => await OpenImportDialogAsync();

        var btnEdit = new Button { Text = "✏ Edit Product", Width = 130, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += async (s, e) => await EditSelectedAsync();

        _btnDelete = new Button { Text = "🗑 Soft Delete", Width = 130, Height = 38 };
        AppTheme.StyleDangerButton(_btnDelete);
        _btnDelete.Click += async (s, e) => await DeleteSelectedAsync();

        _btnRestore = new Button { Text = "♻ Restore Product", Width = 150, Height = 38 };
        AppTheme.StyleSecondaryButton(_btnRestore);
        _btnRestore.ForeColor = AppTheme.AccentSuccess;
        _btnRestore.Click += async (s, e) => await RestoreSelectedAsync();

        _btnHardDelete = new Button { Text = "❌ Permanent Delete", Width = 165, Height = 38 };
        AppTheme.StyleDangerButton(_btnHardDelete);
        _btnHardDelete.Click += async (s, e) => await HardDeleteSelectedAsync();

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnImportExcel);
        actionPanel.Controls.Add(btnEdit);
        actionPanel.Controls.Add(_btnDelete);
        actionPanel.Controls.Add(_btnRestore);
        actionPanel.Controls.Add(_btnHardDelete);

        rootTable.Controls.Add(header, 0, 0);
        rootTable.Controls.Add(pnlStatsTable, 0, 1);
        rootTable.Controls.Add(pnlFilterBar, 0, 2);
        rootTable.Controls.Add(_gridProducts, 0, 3);
        rootTable.Controls.Add(actionPanel, 0, 4);

        Controls.Add(rootTable);
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(0, 0, 8, 0)
        };

        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        valLabel.Text = "0";
        valLabel.Font = new Font("Segoe UI", 13.5f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(14, 8);
        valLabel.AutoSize = true;

        var lblTitle = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(14, 36),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridProducts.Rows.Count) return;

        if (e.ColumnIndex == _gridProducts.Columns["SellingPrice"].Index && e.Value != null)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentSuccess;
        }
        else if (e.ColumnIndex == _gridProducts.Columns["Stock"].Index && e.Value != null)
        {
            var row = _gridProducts.Rows[e.RowIndex];
            int? prodId = row.Cells["Id"].Value as int?;
            var prod = _allProducts.FirstOrDefault(p => p.Id == prodId);

            if (prod != null)
            {
                bool isLow = prod.CurrentStock <= prod.MinimumStock || (prod.Variants != null && prod.Variants.Any(v => v.CurrentStock <= v.MinimumStock));
                bool isOut = prod.CurrentStock <= 0 || (prod.Variants != null && prod.Variants.Count > 0 && prod.Variants.Any(v => v.CurrentStock <= 0));

                e.CellStyle!.Font = AppTheme.FontBodyBold;
                if (isOut)
                {
                    e.CellStyle.ForeColor = AppTheme.AccentDanger;
                }
                else if (isLow)
                {
                    e.CellStyle.ForeColor = AppTheme.AccentWarning;
                }
                else
                {
                    e.CellStyle.ForeColor = AppTheme.TextPrimary;
                }
            }
        }
        else if (e.ColumnIndex == _gridProducts.Columns["SizeColor"].Index && e.Value != null)
        {
            string val = e.Value.ToString() ?? "";
            if (val.Contains("⚠️"))
            {
                e.CellStyle!.ForeColor = AppTheme.AccentWarning;
                e.CellStyle.Font = AppTheme.FontBodyBold;
            }
        }
        else if (e.ColumnIndex == _gridProducts.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                ? AppTheme.AccentSuccess
                : AppTheme.AccentDanger;
        }
    }

    private void Grid_SelectionChanged(object? sender, EventArgs e)
    {
        var id = GetSelectedProductId();
        if (id is null)
        {
            _btnDelete.Enabled = true;
            _btnRestore.Enabled = false;
            _btnHardDelete.Enabled = false;
            return;
        }

        var product = _allProducts.FirstOrDefault(p => p.Id == id.Value);
        if (product != null)
        {
            _btnDelete.Enabled = product.IsActive;
            _btnRestore.Enabled = !product.IsActive;
            _btnHardDelete.Enabled = !product.IsActive;
        }
    }

    public async Task LoadProductsAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allProducts = (await _productService.GetAllIncludingInactiveAsync()).ToList();
            _categories = (await _categoryService.GetAllAsync()).ToList();

            void PopulateCategoryDropdown()
            {
                var catList = new List<CategoryDto> { new CategoryDto(0, "All Categories", "", true, 0) };
                catList.AddRange(_categories);
                
                int prevSelected = _cmbCategoryFilter.SelectedValue is int id ? id : 0;
                _cmbCategoryFilter.DataSource = null;
                _cmbCategoryFilter.DisplayMember = "Name";
                _cmbCategoryFilter.ValueMember = "Id";
                _cmbCategoryFilter.DataSource = catList;

                if (prevSelected > 0 && catList.Any(c => c.Id == prevSelected))
                    _cmbCategoryFilter.SelectedValue = prevSelected;
                else
                    _cmbCategoryFilter.SelectedIndex = 0;
            }

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(() =>
                {
                    PopulateCategoryDropdown();
                    FilterProducts();
                }));
            }
            else
            {
                PopulateCategoryDropdown();
                FilterProducts();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load products: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterProducts()
    {
        void Populate()
        {
            var term = _txtSearch?.Text?.Trim().ToLower() ?? "";
            int selectedCatId = _cmbCategoryFilter?.SelectedValue is int catId ? catId : 0;
            int statusIdx = _cmbStatusFilter?.SelectedIndex ?? 0;
            int stockIdx = _cmbStockFilter?.SelectedIndex ?? 0;

            var filtered = _allProducts.Where(p =>
            {
                // Category Filter
                if (selectedCatId > 0 && p.CategoryId != selectedCatId)
                    return false;

                // Status Filter
                if (statusIdx == 1 && !p.IsActive) return false;
                if (statusIdx == 2 && !p.IsActive) return false;

                // Stock & Variant Level Filter:
                // 0: All Stock Levels
                // 1: Low Stock Products (p.CurrentStock <= p.MinimumStock)
                // 2: Low Variant Stock (Any variant with CurrentStock <= MinimumStock)
                // 3: Any Low Stock (Product or Variant <= MinimumStock)
                // 4: Out of Stock (Product CurrentStock <= 0 or any variant CurrentStock <= 0)
                // 5: In Stock (> 0)
                bool isProductLow = p.CurrentStock <= p.MinimumStock;
                bool isAnyVariantLow = p.Variants != null && p.Variants.Count > 0 && p.Variants.Any(v => v.CurrentStock <= v.MinimumStock);
                bool isOutOfStock = p.CurrentStock <= 0 || (p.Variants != null && p.Variants.Count > 0 && p.Variants.Any(v => v.CurrentStock <= 0));
                bool isInStock = p.CurrentStock > 0 && (p.Variants == null || p.Variants.Count == 0 || p.Variants.All(v => v.CurrentStock > 0));

                if (stockIdx == 1 && !isProductLow) return false;
                if (stockIdx == 2 && !isAnyVariantLow) return false;
                if (stockIdx == 3 && !(isProductLow || isAnyVariantLow)) return false;
                if (stockIdx == 4 && !isOutOfStock) return false;
                if (stockIdx == 5 && !isInStock) return false;

                // Search Term (matches product name, barcode, brand, sport, color, size, and variant colors/sizes/SKUs)
                if (!string.IsNullOrEmpty(term))
                {
                    bool matches = p.Name.ToLower().Contains(term) ||
                                   (p.Barcode?.ToLower().Contains(term) ?? false) ||
                                   (p.BrandName?.ToLower().Contains(term) ?? false) ||
                                   (p.Sport?.ToLower().Contains(term) ?? false) ||
                                   (p.Color?.ToLower().Contains(term) ?? false) ||
                                   (p.Size?.ToLower().Contains(term) ?? false);

                    if (!matches && p.Variants != null && p.Variants.Count > 0)
                    {
                        matches = p.Variants.Any(v =>
                            (v.Color?.ToLower().Contains(term) ?? false) ||
                            (v.Size?.ToLower().Contains(term) ?? false) ||
                            (v.Sku?.ToLower().Contains(term) ?? false)
                        );
                    }

                    if (!matches) return false;
                }

                return true;
            }).ToList();

            _gridProducts.Rows.Clear();
            foreach (var p in filtered)
            {
                string sizeColor;
                if (p.Variants != null && p.Variants.Count > 0)
                {
                    int lowVarCount = p.Variants.Count(v => v.CurrentStock <= v.MinimumStock);
                    if (lowVarCount > 0)
                    {
                        sizeColor = $"{p.Variants.Count} Variants (⚠️ {lowVarCount} Low)";
                    }
                    else
                    {
                        sizeColor = $"{p.Variants.Count} Variants";
                    }
                }
                else
                {
                    sizeColor = string.Join(" / ", new[] { p.Size, p.Color }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    if (string.IsNullOrWhiteSpace(sizeColor)) sizeColor = "—";
                }

                _gridProducts.Rows.Add(
                    p.Id,
                    p.Name,
                    string.IsNullOrWhiteSpace(p.Barcode) ? "—" : p.Barcode,
                    p.CategoryName ?? "—",
                    p.BrandName ?? "—",
                    sizeColor,
                    p.Sport ?? "—",
                    UIHelper.FormatCurrency(p.PurchasePrice),
                    UIHelper.FormatCurrency(p.SellingPrice) + (string.IsNullOrWhiteSpace(p.Unit) || p.Unit.Equals("Pcs", StringComparison.OrdinalIgnoreCase) ? "" : $" /{p.Unit}"),
                    $"{p.CurrentStock:N0} {(string.IsNullOrWhiteSpace(p.Unit) ? "Pcs" : p.Unit)}",
                    p.IsActive ? "Active" : "Inactive"
                );
            }

            decimal totalValuation = _allProducts.Where(p => p.IsActive).Sum(p => p.PurchasePrice * p.CurrentStock);
            int lowStockAlertCount = _allProducts.Count(p => p.IsActive && (p.CurrentStock <= p.MinimumStock || (p.Variants != null && p.Variants.Any(v => v.CurrentStock <= v.MinimumStock))));

            _lblTotalProducts.Text = _allProducts.Count.ToString("N0");
            _lblActiveProducts.Text = _allProducts.Count(p => p.IsActive).ToString("N0");
            _lblTotalValuation.Text = UIHelper.FormatCurrency(totalValuation);
            _lblLowStockCount.Text = lowStockAlertCount.ToString("N0");
            _gridProducts.Refresh();

            Grid_SelectionChanged(null, EventArgs.Empty);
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

    private int? GetSelectedProductId()
    {
        if (_gridProducts.CurrentRow is null) return null;
        return _gridProducts.CurrentRow.Cells["Id"].Value is int id ? id : null;
    }

    private async Task OpenEditorAsync(int? productId = null)
    {
        using var editor = new ProductEditForm(_serviceProvider, productId);
        if (editor.ShowDialog(this) == DialogResult.OK)
        {
            await LoadProductsAsync();
        }
    }

    private async Task OpenImportDialogAsync()
    {
        if (_categories.Count == 0)
        {
            _categories = (await _categoryService.GetAllAsync()).ToList();
        }

        var settingService = _serviceProvider.GetRequiredService<ISettingService>();
        using var dlg = new ImportProductsDialog(_productService, _categories, null, settingService);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _categories = (await _categoryService.GetAllAsync()).ToList();
            await LoadProductsAsync();
        }
    }

    private async Task EditSelectedAsync()
    {
        var id = GetSelectedProductId();
        if (id is null)
        {
            UIHelper.ShowWarning("Please select a product to edit.");
            return;
        }
        await OpenEditorAsync(id.Value);
    }

    private async Task DeleteSelectedAsync()
    {
        var id = GetSelectedProductId();
        if (id is null)
        {
            UIHelper.ShowWarning("Please select a product to delete.");
            return;
        }

        string name = (string)_gridProducts.CurrentRow!.Cells["Name"].Value;
        if (!UIHelper.Confirm($"Are you sure you want to soft-delete product '{name}'?", "Delete Product"))
            return;

        try
        {
            await _productService.DeleteAsync(id.Value);
            UIHelper.ShowSuccess($"Product '{name}' deleted successfully.");
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Delete failed: {ex.Message}");
        }
    }

    private async Task RestoreSelectedAsync()
    {
        var id = GetSelectedProductId();
        if (id is null)
        {
            UIHelper.ShowWarning("Please select a product to restore.");
            return;
        }

        string name = (string)_gridProducts.CurrentRow!.Cells["Name"].Value;
        if (!UIHelper.Confirm($"Are you sure you want to restore / reactivate product '{name}'?", "Restore Product"))
            return;

        try
        {
            await _productService.RestoreAsync(id.Value);
            UIHelper.ShowSuccess($"Product '{name}' restored successfully.");
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Restore failed: {ex.Message}");
        }
    }

    private async Task HardDeleteSelectedAsync()
    {
        var id = GetSelectedProductId();
        if (id is null)
        {
            UIHelper.ShowWarning("Please select an inactive product to permanently delete.");
            return;
        }

        string name = (string)_gridProducts.CurrentRow!.Cells["Name"].Value;

        var result = MessageBox.Show(
            $"⚠️ PERMANENT DELETION WARNING:\n\n" +
            $"Are you sure you want to PERMANENTLY delete product '{name}' from the database?\n\n" +
            $"• This action CANNOT be undone!\n" +
            $"• If an old customer comes back with an old invoice/receipt for this product in the future, it cannot be returned or restored to inventory.\n\n" +
            $"Do you agree and wish to permanently delete this product?",
            "Confirm Permanent Deletion",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2
        );

        if (result != DialogResult.Yes)
            return;

        try
        {
            await _productService.HardDeleteAsync(id.Value);
            UIHelper.ShowSuccess($"Product '{name}' has been permanently deleted from the database.");
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Permanent deletion failed: {ex.Message}");
        }
    }
}
