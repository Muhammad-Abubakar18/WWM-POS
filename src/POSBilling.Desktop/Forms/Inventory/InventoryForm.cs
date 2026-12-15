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

public sealed class InventoryForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IProductService _productService;
    
    private TextBox _txtSearch = null!;
    private DataGridView _grid = null!;
    private Label _lblTotalItems = null!;
    private Label _lblTotalUnits = null!;
    private Label _lblLowStock = null!;
    private Label _lblOutOfStock = null!;
    private List<ProductDto> _allProducts = new();
    private bool _isLoading = false;

    public InventoryForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _productService = serviceProvider.GetRequiredService<IProductService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Inventory & Stock Management";
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        Size = new Size(1180, 720);
        MinimumSize = new Size(1024, 640);

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 74F)); // Row 1: KPI Stats & Filters
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: DataGrid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 3: Action Buttons

        // ── 1. Header Panel ──────────────────────────────────────────
        var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        var lblTitle = new Label
        {
            Text = "📦 Inventory & Stock Control",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Monitor live stock levels, log manual stock movements, adjust minimum reorder alerts, and view movement audits.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats & Filter Toolbar ────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        _lblTotalItems = new Label();
        var cardTotal = BuildStatCard("Total SKUs", "📦", AppTheme.AccentPrimary, _lblTotalItems);
        cardTotal.Location = new Point(0, 0);
        cardTotal.Size = new Size(140, 66);

        _lblTotalUnits = new Label();
        var cardUnits = BuildStatCard("Stock Units", "📊", AppTheme.AccentSuccess, _lblTotalUnits);
        cardUnits.Location = new Point(150, 0);
        cardUnits.Size = new Size(150, 66);

        _lblLowStock = new Label();
        var cardLow = BuildStatCard("Low Stock", "⚠️", AppTheme.AccentWarning, _lblLowStock);
        cardLow.Location = new Point(310, 0);
        cardLow.Size = new Size(140, 66);

        _lblOutOfStock = new Label();
        var cardOut = BuildStatCard("Out of Stock", "❌", AppTheme.AccentDanger, _lblOutOfStock);
        cardOut.Location = new Point(460, 0);
        cardOut.Size = new Size(150, 66);

        // Search & Refresh (Right)
        var pnlRight = new FlowLayoutPanel
        {
            Location = new Point(620, 10),
            Height = 56,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 250, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search SKU / Product...");
        pnlSearch.Width = 250;
        _txtSearch.TextChanged += (s, e) => FilterGrid();

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 95, Height = 40 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadDataAsync();

        pnlRight.Controls.Add(pnlSearch);
        pnlRight.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardTotal);
        toolContainer.Controls.Add(cardUnits);
        toolContainer.Controls.Add(cardLow);
        toolContainer.Controls.Add(cardOut);
        toolContainer.Controls.Add(pnlRight);

        // ── 3. DataGridView ──────────────────────────────────────────
        _grid = new DataGridView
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

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 40, Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Product Name", FillWeight = 190 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Barcode", HeaderText = "Barcode", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 130 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CurrentStock", HeaderText = "Stock In Hand", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MinimumStock", HeaderText = "Min Reorder Level", FillWeight = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Inventory Status", FillWeight = 110 });

        _grid.CellFormatting += Grid_CellFormatting;

        // ── 4. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnStockIn = new Button { Text = "📥 Stock In", Width = 115, Height = 38 };
        AppTheme.StyleCustomColorButton(btnStockIn, AppTheme.AccentSuccess);
        btnStockIn.Click += (s, e) => OpenMovementForm(StockMovementType.StockIn);

        var btnStockOut = new Button { Text = "📤 Stock Out", Width = 115, Height = 38 };
        AppTheme.StyleDangerButton(btnStockOut);
        btnStockOut.Click += (s, e) => OpenMovementForm(StockMovementType.StockOut);

        var btnAdjust = new Button { Text = "⚙ Adjust Stock", Width = 130, Height = 38 };
        AppTheme.StyleCustomColorButton(btnAdjust, AppTheme.AccentWarning);
        btnAdjust.Click += (s, e) => OpenMovementForm(StockMovementType.Adjustment);

        var btnMinStock = new Button { Text = "🏷 Set Min Level", Width = 140, Height = 38 };
        AppTheme.StyleSecondaryButton(btnMinStock);
        btnMinStock.Click += async (s, e) => await OpenMinStockFormAsync();

        var btnHistory = new Button { Text = "📜 Movement History", Width = 160, Height = 38 };
        AppTheme.StyleSecondaryButton(btnHistory);
        btnHistory.Click += (s, e) => OpenHistoryForm();

        actionPanel.Controls.Add(btnStockIn);
        actionPanel.Controls.Add(btnStockOut);
        actionPanel.Controls.Add(btnAdjust);
        actionPanel.Controls.Add(btnMinStock);
        actionPanel.Controls.Add(btnHistory);

        rootTable.Controls.Add(header, 0, 0);
        rootTable.Controls.Add(toolContainer, 0, 1);
        rootTable.Controls.Add(_grid, 0, 2);
        rootTable.Controls.Add(actionPanel, 0, 3);

        Controls.Add(rootTable);
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel)
    {
        var card = new Panel
        {
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(0, 0, 10, 0)
        };

        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        valLabel.Text = "0";
        valLabel.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(12, 10);
        valLabel.AutoSize = true;

        var lblTitle = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 38),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["CurrentStock"].Index && e.Value != null)
        {
            if (int.TryParse(e.Value.ToString(), out int qty))
            {
                e.CellStyle!.Font = AppTheme.FontBodyBold;
                e.CellStyle.ForeColor = qty <= 0 ? AppTheme.AccentDanger : (qty <= 5 ? AppTheme.AccentWarning : AppTheme.TextPrimary);
            }
        }
        else if (e.ColumnIndex == _grid.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            if (status.Equals("Out of Stock", StringComparison.OrdinalIgnoreCase))
                e.CellStyle.ForeColor = AppTheme.AccentDanger;
            else if (status.Equals("Low Stock", StringComparison.OrdinalIgnoreCase))
                e.CellStyle.ForeColor = AppTheme.AccentWarning;
            else
                e.CellStyle.ForeColor = AppTheme.AccentSuccess;
        }
    }

    public async Task LoadDataAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allProducts = (await _productService.GetAllAsync()).ToList();

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterGrid));
            }
            else
            {
                FilterGrid();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load inventory: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterGrid()
    {
        void Populate()
        {
            var term = _txtSearch?.Text?.Trim().ToLower() ?? "";
            var filtered = string.IsNullOrEmpty(term)
                ? _allProducts
                : _allProducts.Where(p =>
                    p.Name.ToLower().Contains(term) ||
                    (p.Barcode?.ToLower().Contains(term) ?? false) ||
                    (p.CategoryName?.ToLower().Contains(term) ?? false)
                ).ToList();

            _grid.Rows.Clear();
            foreach (var p in filtered)
            {
                var activeVariants = p.Variants?.Where(v => v.IsActive).ToList();
                string status;
                string displayName = p.Name;

                if (activeVariants != null && activeVariants.Count > 0)
                {
                    displayName += $"  🎨 ({activeVariants.Count} variants)";
                    if (activeVariants.All(v => v.CurrentStock <= 0))
                        status = "Out of Stock (All Variants)";
                    else if (activeVariants.Any(v => v.CurrentStock <= v.MinimumStock))
                        status = "⚠️ Variant Low Stock";
                    else
                        status = "In Stock";
                }
                else
                {
                    status = p.CurrentStock <= 0 ? "Out of Stock" : (p.CurrentStock <= p.MinimumStock ? "Low Stock" : "In Stock");
                }

                _grid.Rows.Add(
                    p.Id,
                    displayName,
                    string.IsNullOrWhiteSpace(p.Barcode) ? "—" : p.Barcode,
                    p.CategoryName ?? "—",
                    p.CurrentStock.ToString("N0"),
                    p.MinimumStock.ToString("N0"),
                    status
                );
            }

            int totalUnits = _allProducts.Sum(p => p.CurrentStock);
            int lowStockCount = _allProducts.Count(p => p.CurrentStock > 0 && p.CurrentStock <= p.MinimumStock);
            int outOfStockCount = _allProducts.Count(p => p.CurrentStock <= 0);

            _lblTotalItems.Text = _allProducts.Count.ToString("N0");
            _lblTotalUnits.Text = totalUnits.ToString("N0");
            _lblLowStock.Text = lowStockCount.ToString("N0");
            _lblOutOfStock.Text = outOfStockCount.ToString("N0");
            _grid.Refresh();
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

    private void OpenMovementForm(StockMovementType type)
    {
        int? productId = null;
        if (_grid.SelectedRows.Count > 0)
        {
            productId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        }

        using var form = new InventoryMovementForm(_serviceProvider, type, productId);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            _ = LoadDataAsync();
        }
    }

    private void OpenHistoryForm()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a product to view its movement history.");
            return;
        }

        int productId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        string productName = _grid.SelectedRows[0].Cells["Name"].Value?.ToString() ?? "Product";
        using var form = new InventoryHistoryForm(_serviceProvider, productId, productName);
        form.ShowDialog(this);
    }

    private async Task OpenMinStockFormAsync()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a product to adjust its minimum reorder level.");
            return;
        }

        int productId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        using var form = new AdjustMinStockForm(_serviceProvider, productId);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadDataAsync();
        }
    }
}
