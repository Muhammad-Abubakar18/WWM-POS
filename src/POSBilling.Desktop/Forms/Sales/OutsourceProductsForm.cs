using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Sales;

public sealed class OutsourceProductsForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISaleService _saleService;

    // KPI Controls
    private Label _lblPendingCount = null!;
    private Label _lblPendingTitle = null!;
    private Label _lblRevenue = null!;
    private Label _lblRevenueTitle = null!;
    private Label _lblProfit = null!;
    private Label _lblProfitTitle = null!;
    private Label _lblMargin = null!;
    private Label _lblMarginTitle = null!;

    // Filter Controls
    private ComboBox _cmbPeriod = null!;
    private Button _btnFilterPending = null!;
    private Button _btnFilterSettled = null!;
    private Button _btnFilterAll = null!;
    private TextBox _txtSearch = null!;

    // Grid
    private DataGridView _grid = null!;

    // State
    private List<OutsourceBillDto> _allBills = new();
    private string _currentFilter = "Pending"; // "Pending", "Settled", "All"
    private bool _isLoading = false;

    public OutsourceProductsForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        InitializeComponent();
        Load += async (s, e) => await LoadBillsAsync();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Outsource Bills & Products";
        Dock = DockStyle.Fill;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 100F)); // KPI Cards
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));  // Filters Toolbar
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // Grid & Action bar

        // 1. Header
        var headerPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "🤝 Outsource Bills & Arranged Products",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Track items arranged from neighboring shopkeepers on customer demand, enter purchase costs, and calculate clean monthly profit.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 26),
            AutoSize = true
        };
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        // 2. KPI Cards (Monthly-scoped with auto-reset)
        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8),
            BackColor = Color.Transparent
        };
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpiPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        kpiPanel.Controls.Add(CreateKpiCard("⏳ Awaiting Base Cost", "0 bills", Color.FromArgb(245, 158, 11), out _lblPendingCount, out _lblPendingTitle), 0, 0);
        kpiPanel.Controls.Add(CreateKpiCard("💰 Outsource Revenue", "PKR 0", AppTheme.AccentPrimary, out _lblRevenue, out _lblRevenueTitle), 1, 0);
        kpiPanel.Controls.Add(CreateKpiCard("💎 Clean Net Profit", "PKR 0", AppTheme.AccentSuccess, out _lblProfit, out _lblProfitTitle), 2, 0);
        kpiPanel.Controls.Add(CreateKpiCard("📈 Profit Margin", "0.0%", Color.FromArgb(168, 85, 247), out _lblMargin, out _lblMarginTitle), 3, 0);

        // 3. Filters Toolbar
        var filterPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 8)
        };

        _btnFilterPending = new Button
        {
            Text = "⏳ Pending Base Cost",
            Size = new Size(170, 36),
            Location = new Point(0, 4),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(_btnFilterPending);
        _btnFilterPending.Click += (s, e) => SwitchFilter("Pending");

        _btnFilterSettled = new Button
        {
            Text = "✓ Settled Bills",
            Size = new Size(130, 36),
            Location = new Point(176, 4),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(_btnFilterSettled);
        _btnFilterSettled.Click += (s, e) => SwitchFilter("Settled");

        _btnFilterAll = new Button
        {
            Text = "All Records",
            Size = new Size(110, 36),
            Location = new Point(312, 4),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(_btnFilterAll);
        _btnFilterAll.Click += (s, e) => SwitchFilter("All");

        _cmbPeriod = new ComboBox
        {
            Location = new Point(428, 6),
            Size = new Size(130, 32),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput
        };
        _cmbPeriod.Items.AddRange(new string[] { "Today", "Yesterday", "Last 30 Days", "This Month", "Last Month", "This Year", "All Time" });
        _cmbPeriod.SelectedIndex = 0; // Default: Today
        _cmbPeriod.SelectedIndexChanged += (s, e) =>
        {
            UpdateKpiStats();
            ApplyFilter();
        };

        var pnlSearch = new Panel
        {
            Size = new Size(240, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(filterPanel.Width - 355, 4),
            BackColor = AppTheme.BackgroundPanel,
            BorderStyle = BorderStyle.FixedSingle
        };
        filterPanel.Resize += (s, e) => pnlSearch.Location = new Point(filterPanel.Width - 355, 4);

        var lblSearchIcon = new Label
        {
            Text = "🔍",
            Size = new Size(26, 32),
            Location = new Point(4, 3),
            Font = new Font("Segoe UI", 9f),
            ForeColor = AppTheme.TextSecondary,
            TextAlign = ContentAlignment.MiddleCenter
        };

        _txtSearch = new TextBox
        {
            Location = new Point(32, 6),
            Size = new Size(200, 24),
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.None,
            Font = AppTheme.FontBody,
            PlaceholderText = "Search invoice, item..."
        };
        _txtSearch.TextChanged += (s, e) => ApplyFilter();

        pnlSearch.Controls.Add(lblSearchIcon);
        pnlSearch.Controls.Add(_txtSearch);

        var btnRefresh = new Button
        {
            Text = "🔄 Refresh",
            Size = new Size(95, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(filterPanel.Width - 100, 4),
            Cursor = Cursors.Hand
        };
        filterPanel.Resize += (s, e) => btnRefresh.Location = new Point(filterPanel.Width - 100, 4);
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadBillsAsync();

        filterPanel.Controls.Add(_btnFilterPending);
        filterPanel.Controls.Add(_btnFilterSettled);
        filterPanel.Controls.Add(_btnFilterAll);
        filterPanel.Controls.Add(_cmbPeriod);
        filterPanel.Controls.Add(pnlSearch);
        filterPanel.Controls.Add(btnRefresh);

        // 4. Grid & Bottom Action Table
        var gridTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        gridTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        gridTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundPanel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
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
            RowTemplate = { Height = 42 }
        };
        _grid.CellDoubleClick += (s, e) => OpenSettleDialogForSelected();
        _grid.CellClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "ActionBtn")
            {
                OpenSettleDialogForSelected();
            }
        };

        SetupGridColumns();

        // Bottom Action Bar
        var bottomBar = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };

        var btnSettleCost = new Button
        {
            Text = "✏️ Enter Base Price / Settle Outsource Profit",
            Size = new Size(310, 38),
            Location = new Point(0, 4),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(btnSettleCost);
        btnSettleCost.Click += (s, e) => OpenSettleDialogForSelected();

        var btnViewSale = new Button
        {
            Text = "🧾 View Full Invoice Details",
            Size = new Size(210, 38),
            Location = new Point(320, 4),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnViewSale);
        btnViewSale.Click += (s, e) => ViewSelectedSaleDetails();

        bottomBar.Controls.Add(btnSettleCost);
        bottomBar.Controls.Add(btnViewSale);

        gridTable.Controls.Add(_grid, 0, 0);
        gridTable.Controls.Add(bottomBar, 0, 1);

        rootTable.Controls.Add(headerPanel, 0, 0);
        rootTable.Controls.Add(kpiPanel, 0, 1);
        rootTable.Controls.Add(filterPanel, 0, 2);
        rootTable.Controls.Add(gridTable, 0, 3);

        Controls.Add(rootTable);
    }

    private static Panel CreateKpiCard(string title, string initialValue, Color accentColor, out Label lblValue, out Label lblTitle)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(4)
        };

        lblTitle = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 20
        };

        lblValue = new Label
        {
            Text = initialValue,
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = accentColor,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        card.Controls.Add(lblValue);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void SetupGridColumns()
    {
        _grid.Columns.Clear();

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SaleId", HeaderText = "ID", Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "InvoiceNumber", HeaderText = "Invoice #", FillWeight = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SaleDate", HeaderText = "Sale Date", FillWeight = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Customer", HeaderText = "Customer", FillWeight = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ItemsSummary", HeaderText = "Arranged Items (Outsourced)", FillWeight = 180 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalBill", HeaderText = "Selling Total", FillWeight = 90, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalCost", HeaderText = "Neighbor Cost", FillWeight = 95, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalProfit", HeaderText = "Clean Profit", FillWeight = 90, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Margin", HeaderText = "Margin %", FillWeight = 70, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 110 });

        var actionCol = new DataGridViewButtonColumn
        {
            Name = "ActionBtn",
            HeaderText = "Action",
            Text = "✏️ Enter Base Price",
            UseColumnTextForButtonValue = true,
            FillWeight = 120,
            FlatStyle = FlatStyle.Flat
        };
        _grid.Columns.Add(actionCol);
    }

    private async Task LoadBillsAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            var bills = await _saleService.GetOutsourceBillsAsync();
            _allBills = bills.ToList();
            UpdateKpiStats();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error loading outsource bills: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private IEnumerable<OutsourceBillDto> GetPeriodFilteredBills()
    {
        var now = DateTime.Today;
        return (_cmbPeriod.SelectedItem?.ToString()) switch
        {
            "Today" => _allBills.Where(b => b.SaleDate.Date == now),
            "Yesterday" => _allBills.Where(b => b.SaleDate.Date == now.AddDays(-1)),
            "Last 30 Days" => _allBills.Where(b => b.SaleDate.Date >= now.AddDays(-30) && b.SaleDate.Date <= now),
            "This Month" => _allBills.Where(b => b.SaleDate.Year == now.Year && b.SaleDate.Month == now.Month),
            "Last Month" => _allBills.Where(b => b.SaleDate.Date >= new DateTime(now.AddMonths(-1).Year, now.AddMonths(-1).Month, 1) && b.SaleDate.Date <= new DateTime(now.AddMonths(-1).Year, now.AddMonths(-1).Month, DateTime.DaysInMonth(now.AddMonths(-1).Year, now.AddMonths(-1).Month))),
            "This Year" => _allBills.Where(b => b.SaleDate.Year == now.Year),
            _ => _allBills
        };
    }

    private void UpdateKpiStats()
    {
        var periodBills = GetPeriodFilteredBills().ToList();
        var pendingInPeriod = periodBills.Where(b => b.HasPendingOutsourceCost).ToList();
        int pendingCount = pendingInPeriod.Count;

        decimal periodRevenue = periodBills.Sum(b => b.TotalBill);

        var settledInPeriod = periodBills.Where(b => !b.HasPendingOutsourceCost).ToList();
        decimal periodProfit = settledInPeriod.Sum(b => b.TotalProfit);
        decimal settledRevenue = settledInPeriod.Sum(b => b.TotalBill);
        decimal periodMargin = settledRevenue > 0 ? ((periodProfit / settledRevenue) * 100m) : 0m;

        if (_lblPendingTitle != null) _lblPendingTitle.Text = "⏳ Awaiting Base Cost";
        if (_lblRevenueTitle != null) _lblRevenueTitle.Text = "💰 Outsource Revenue";
        if (_lblProfitTitle != null) _lblProfitTitle.Text = "💎 Clean Net Profit";
        if (_lblMarginTitle != null) _lblMarginTitle.Text = "📈 Profit Margin";

        _lblPendingCount.Text = pendingCount > 0 ? $"{pendingCount} {(pendingCount == 1 ? "bill" : "bills")}" : "0 bills (All Settled)";
        _lblPendingCount.ForeColor = pendingCount > 0 ? Color.FromArgb(245, 158, 11) : AppTheme.AccentSuccess;

        _lblRevenue.Text = $"PKR {periodRevenue:N0}";
        _lblProfit.Text = $"PKR {periodProfit:N0}";
        _lblMargin.Text = $"{periodMargin:F1}%";
    }

    private void SwitchFilter(string filter)
    {
        _currentFilter = filter;

        // Update button styles
        AppTheme.StyleSecondaryButton(_btnFilterPending);
        AppTheme.StyleSecondaryButton(_btnFilterSettled);
        AppTheme.StyleSecondaryButton(_btnFilterAll);

        if (filter == "Pending") AppTheme.StylePrimaryButton(_btnFilterPending);
        else if (filter == "Settled") AppTheme.StylePrimaryButton(_btnFilterSettled);
        else AppTheme.StylePrimaryButton(_btnFilterAll);

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        IEnumerable<OutsourceBillDto> filtered = GetPeriodFilteredBills();

        if (_currentFilter == "Pending")
            filtered = filtered.Where(b => b.HasPendingOutsourceCost);
        else if (_currentFilter == "Settled")
            filtered = filtered.Where(b => !b.HasPendingOutsourceCost);

        var query = _txtSearch.Text.Trim();
        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(b =>
                b.InvoiceNumber.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (b.CustomerName != null && b.CustomerName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (b.CustomerPhone != null && b.CustomerPhone.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (b.SalesmanName != null && b.SalesmanName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                b.OutsourceItems.Any(i => i.ItemName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                          (i.SupplierName != null && i.SupplierName.Contains(query, StringComparison.OrdinalIgnoreCase)))
            );
        }

        var list = filtered.ToList();
        _grid.Rows.Clear();

        foreach (var bill in list)
        {
            var itemsDesc = string.Join(", ", bill.OutsourceItems.Select(i => $"{i.ItemName} (x{i.Quantity})"));
            var costDesc = bill.HasPendingOutsourceCost ? (bill.TotalCost > 0 ? $"PKR {bill.TotalCost:N0} (Partial)" : "⏳ Pending") : $"PKR {bill.TotalCost:N0}";
            var profitDesc = bill.HasPendingOutsourceCost ? "⏳ Pending Cost" : $"PKR {bill.TotalProfit:N0}";
            var marginDesc = bill.HasPendingOutsourceCost ? "—" : $"{bill.ProfitMarginPercent:F1}%";

            int rowIndex = _grid.Rows.Add(
                bill.SaleId,
                bill.InvoiceNumber,
                bill.FormattedSaleDate,
                $"{bill.CustomerName ?? "Walk-in"}\n{(string.IsNullOrEmpty(bill.CustomerPhone) ? "" : bill.CustomerPhone)}",
                itemsDesc,
                $"PKR {bill.TotalBill:N0}",
                costDesc,
                profitDesc,
                marginDesc,
                bill.StatusBadge
            );

            var row = _grid.Rows[rowIndex];
            if (bill.HasPendingOutsourceCost)
            {
                row.Cells["Status"].Style.ForeColor = Color.FromArgb(245, 158, 11);
                row.Cells["TotalProfit"].Style.ForeColor = Color.FromArgb(245, 158, 11);
            }
            else
            {
                row.Cells["Status"].Style.ForeColor = AppTheme.AccentSuccess;
                row.Cells["TotalProfit"].Style.ForeColor = bill.TotalProfit >= 0 ? AppTheme.AccentSuccess : AppTheme.AccentDanger;
            }
        }
    }

    private OutsourceBillDto? GetSelectedBill()
    {
        if (_grid.SelectedRows.Count == 0) return null;
        var row = _grid.SelectedRows[0];
        if (row.Cells["SaleId"].Value is int saleId)
        {
            return _allBills.FirstOrDefault(b => b.SaleId == saleId);
        }
        return null;
    }

    private void OpenSettleDialogForSelected()
    {
        var bill = GetSelectedBill();
        if (bill == null)
        {
            UIHelper.ShowWarning("Please select an outsource bill from the list.");
            return;
        }

        using var dlg = new SettleOutsourceCostDialog(_saleService, bill);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            _ = LoadBillsAsync();
        }
    }

    private async void ViewSelectedSaleDetails()
    {
        var bill = GetSelectedBill();
        if (bill == null)
        {
            UIHelper.ShowWarning("Please select a bill to view.");
            return;
        }

        var saleDto = await _saleService.GetByIdAsync(bill.SaleId);
        if (saleDto != null)
        {
            var detailsForm = new SaleDetailsForm(saleDto, _serviceProvider);
            detailsForm.ShowDialog();
        }
    }
}
