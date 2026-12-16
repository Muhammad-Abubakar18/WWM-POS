using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.WinForms;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace POSBilling.Desktop.Forms.Reports;

/// <summary>
/// Full Reports screen — Module 8.
/// Features: Analytics Dashboard & Detailed Data Grids.
/// </summary>
public sealed class ReportsForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IReportService _reportService;

    // Filters
    private DateTimePicker _dtpStart = null!;
    private DateTimePicker _dtpEnd = null!;
    private ComboBox _cmbGrouping = null!;
    private Button _btnGenerate = null!;
    private ComboBox _cmbReportType = null!; // For Grid Tab

    // Dashboard Elements
    private Label _lblGrandTotal = null!;
    private Label _lblTotalExpenses = null!;
    private Label _lblPendingExpenses = null!;
    private Label _lblNetSales = null!;
    private Label _lblRawProfit = null!;
    private Label _lblNetProfit = null!;
    private Label _lblCashSales = null!;
    private Panel _cashDrawerPanel = null!;
    private readonly ToolTip _cashDrawerToolTip = new ToolTip
    {
        IsBalloon = false,
        ShowAlways = true,
        InitialDelay = 100,
        ReshowDelay = 100,
        AutoPopDelay = 12000,
        BackColor = Color.FromArgb(15, 23, 42),
        ForeColor = Color.White
    };
    private Label _lblCardSales = null!;
    private Panel _cardOnlineSalesPanel = null!;
    private Label _lblPendingAmount = null!;
    private Label _lblTotalReceived = null!;
    private Panel _grossSalesPanel = null!;
    private Panel _rawProfitPanel = null!;
    private Panel _netProfitPanel = null!;
    private Panel _totalReceivedPanel = null!;

    private static ToolTip CreateReportToolTip() => new()
    {
        IsBalloon = false,
        ShowAlways = true,
        InitialDelay = 100,
        ReshowDelay = 100,
        AutoPopDelay = 15000,
        BackColor = Color.FromArgb(15, 23, 42),
        ForeColor = Color.White
    };

    private readonly ToolTip _grossSalesToolTip = CreateReportToolTip();
    private readonly ToolTip _profitToolTip = CreateReportToolTip();
    private readonly ToolTip _onlineBreakdownToolTip = CreateReportToolTip();
    private readonly ToolTip _totalReceivedToolTip = CreateReportToolTip();
    
    private CartesianChart _trendChart = null!;
    private CartesianChart _topProductsChart = null!;
    private CartesianChart _lowProductsChart = null!;
    private Label _lblStockSoldQty = null!;
    private Label _lblStockSoldValue = null!;

    // Grid Elements
    private DataGridView _gridReports = null!;
    private Label _lblGridSummary = null!;
    private TableLayoutPanel _inventoryKpiPanel = null!;
    private Label _lblInvPurchaseValue = null!;
    private Label _lblInvSaleValue = null!;
    private Label _lblInvTotalStock = null!;
    private Label _lblInvTotalSold = null!;

    // Salesmen Performance Elements
    private CartesianChart _salesmenChart = null!;
    private DataGridView _gridSalesmen = null!;
    private CartesianChart _salesmenTrendChart = null!;
    private bool _isLoading = false;

    public ReportsForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _reportService = serviceProvider.GetRequiredService<IReportService>();

        InitializeComponent();
        Load += async (_, __) => await LoadReportsAsync();
    }

    public async Task LoadReportsAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        try
        {
            await GenerateDashboardAsync();
            await GenerateSalesmenReportAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load reports: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Analytics & Reports";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1200, 800);
        MinimumSize = new Size(1000, 700);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // ── Header Panel ───────────────────────────────────────────
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 110,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 14, 20, 14)
        };

        var lblTitle = new Label
        {
            Text = "Business Analytics",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(20, 10)
        };

        var lblSubtitle = new Label
        {
            Text = "Monitor your business performance, profit trends, and top products.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(20, 50)
        };

        // Filter Controls
        var filterPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Location = new Point(20, 70),
            BackColor = Color.Transparent,
            Padding = new Padding(0)
        };

        _dtpStart = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 120,
            Font = AppTheme.FontInput,
            Value = DateTime.Today // Default: Today
        };

        _dtpEnd = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 120,
            Font = AppTheme.FontInput,
            Value = DateTime.Today
        };

        var cmbPreset = new ComboBox
        {
            Width = 135,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput
        };
        cmbPreset.Items.AddRange(new string[] { "Today", "Yesterday", "Last 30 Days", "This Month", "Last Month", "This Year", "All Time" });
        cmbPreset.SelectedIndex = 0;
        cmbPreset.SelectedIndexChanged += async (s, e) =>
        {
            var now = DateTime.Today;
            switch (cmbPreset.SelectedItem?.ToString())
            {
                case "Today":
                    _dtpStart.Value = now;
                    _dtpEnd.Value = now;
                    break;
                case "Yesterday":
                    _dtpStart.Value = now.AddDays(-1);
                    _dtpEnd.Value = now.AddDays(-1);
                    break;
                case "Last 30 Days":
                    _dtpStart.Value = now.AddDays(-30);
                    _dtpEnd.Value = now;
                    break;
                case "This Month":
                    _dtpStart.Value = new DateTime(now.Year, now.Month, 1);
                    _dtpEnd.Value = now;
                    break;
                case "Last Month":
                    var prevMonth = now.AddMonths(-1);
                    _dtpStart.Value = new DateTime(prevMonth.Year, prevMonth.Month, 1);
                    _dtpEnd.Value = new DateTime(prevMonth.Year, prevMonth.Month, DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month));
                    break;
                case "This Year":
                    _dtpStart.Value = new DateTime(now.Year, 1, 1);
                    _dtpEnd.Value = now;
                    break;
                case "All Time":
                    _dtpStart.Value = new DateTime(2020, 1, 1);
                    _dtpEnd.Value = now;
                    break;
            }
            await GenerateDashboardAsync();
            await GenerateGridReportAsync();
            await GenerateSalesmenReportAsync();
        };

        _cmbGrouping = new ComboBox
        {
            Width = 110,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput
        };
        _cmbGrouping.Items.AddRange(new string[] { "Daily", "Weekly", "Monthly" });
        _cmbGrouping.SelectedIndex = 0;

        _btnGenerate = new Button { Text = "Refresh", Width = 90, Height = 32 };
        AppTheme.StylePrimaryButton(_btnGenerate);
        _btnGenerate.Click += async (_, __) => { 
            await GenerateDashboardAsync(); 
            await GenerateGridReportAsync(); 
            await GenerateSalesmenReportAsync(); 
        };

        var btnDownloadReport = new Button
        {
            Text = "📥 Download Report (PDF)",
            Height = 32,
            AutoSize = true,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleCustomColorButton(btnDownloadReport, Color.FromArgb(16, 185, 129)); // Emerald Green
        btnDownloadReport.Click += (s, e) =>
        {
            using var exportDlg = new ReportExportDialog(_serviceProvider, _dtpStart.Value, _dtpEnd.Value);
            exportDlg.ShowDialog(this);
        };

        filterPanel.Controls.Add(new Label { Text = "Period:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
        filterPanel.Controls.Add(cmbPreset);
        filterPanel.Controls.Add(new Label { Text = "From:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
        filterPanel.Controls.Add(_dtpStart);
        filterPanel.Controls.Add(new Label { Text = "To:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
        filterPanel.Controls.Add(_dtpEnd);
        filterPanel.Controls.Add(new Label { Text = "Trend By:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
        filterPanel.Controls.Add(_cmbGrouping);
        filterPanel.Controls.Add(new Panel { Width = 8 }); // Spacer
        filterPanel.Controls.Add(_btnGenerate);
        filterPanel.Controls.Add(new Panel { Width = 6 }); // Spacer
        filterPanel.Controls.Add(btnDownloadReport);

        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);
        header.Controls.Add(filterPanel);
        
        Controls.Add(header);

        // ── Tabs ───────────────────────────────────────────
        var tabControl = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.FontBodyBold,
            Padding = new Point(20, 10)
        };
        
        var tabDashboard = new TabPage("Visual Dashboard") { BackColor = AppTheme.BackgroundDark };
        var tabReports = new TabPage("Detailed Grid Reports") { BackColor = AppTheme.BackgroundDark };
        var tabSalesmen = new TabPage("Salesmen Performance") { BackColor = AppTheme.BackgroundDark };

        tabControl.TabPages.Add(tabDashboard);
        tabControl.TabPages.Add(tabReports);
        tabControl.TabPages.Add(tabSalesmen);
        Controls.Add(tabControl);
        tabControl.BringToFront();

        // ====== BUILD DASHBOARD TAB ======
        BuildDashboardTab(tabDashboard);

        // ====== BUILD REPORTS TAB ======
        BuildGridReportsTab(tabReports);

        // ====== BUILD SALESMEN TAB ======
        BuildSalesmenTab(tabSalesmen);

        tabControl.SelectedIndexChanged += async (s, e) =>
        {
            if (tabControl.SelectedIndex == 0)
                await GenerateDashboardAsync();
            else if (tabControl.SelectedIndex == 1)
                await GenerateGridReportAsync();
            else if (tabControl.SelectedIndex == 2)
                await GenerateSalesmenReportAsync();
        };
    }

    private void BuildDashboardTab(TabPage page)
    {
        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(10)
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 146F)); // Row 0: Summary Cards (2 Rows)
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));  // Row 1: Stock Sale Block (2 Cards)
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: Charts

        // Summary Cards Container (2 Rows)
        var cardsContainer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        cardsContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        cardsContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        // Row 1: Core Profitability & Revenue (5 Cards)
        var row1 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = new Padding(0) };
        for (int i = 0; i < 5; i++) row1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));

        _lblGrandTotal    = CreateSummaryCard(row1, 0, "Total Sales (New Bills) ℹ️", AppTheme.AccentPrimary, out _grossSalesPanel);
        _lblTotalExpenses = CreateSummaryCard(row1, 1, "Paid Expenses", Color.FromArgb(168, 85, 247));
        _lblNetSales      = CreateSummaryCard(row1, 2, "Sales After Expenses", AppTheme.AccentHover);
        _lblRawProfit     = CreateSummaryCard(row1, 3, "Product Profit ℹ️", AppTheme.AccentWarning, out _rawProfitPanel);
        _lblNetProfit     = CreateSummaryCard(row1, 4, "Final Profit (After Exp) ℹ️", AppTheme.AccentSuccess, out _netProfitPanel);

        // Row 2: Cash Drawer, Collections & Receivables (5 Cards — Balanced 5x2 Grid)
        var row2 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = new Padding(0) };
        for (int i = 0; i < 5; i++) row2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));

        _lblPendingExpenses = CreateSummaryCard(row2, 0, "Unpaid Expenses", Color.FromArgb(245, 158, 11));
        _lblCashSales       = CreateSummaryCard(row2, 1, "Cash in Hand (Net) ℹ️", AppTheme.AccentSuccess, out _cashDrawerPanel);
        _lblCardSales       = CreateSummaryCard(row2, 2, "Online / Bank Received ℹ️", AppTheme.AccentHover, out _cardOnlineSalesPanel);
        _lblPendingAmount   = CreateSummaryCard(row2, 3, "Customer Pending Bills", Color.FromArgb(234, 88, 12));
        _lblTotalReceived   = CreateSummaryCard(row2, 4, "Total Money Received ℹ️", AppTheme.AccentPrimary, out _totalReceivedPanel);

        cardsContainer.Controls.Add(row1, 0, 0);
        cardsContainer.Controls.Add(row2, 0, 1);

        mainLayout.Controls.Add(cardsContainer, 0, 0);
        mainLayout.SetColumnSpan(cardsContainer, 2);

        // Stock Sale Block (2 Clean Side-by-Side KPI Cards)
        var stockSaleRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 2, 0, 0)
        };
        stockSaleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        stockSaleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        _lblStockSoldQty   = CreateSummaryCard(stockSaleRow, 0, "📦 Stock Sale — Quantity of Stock Sold", AppTheme.AccentPrimary);
        _lblStockSoldValue = CreateSummaryCard(stockSaleRow, 1, "🏷️ Stock Sale — Value / Price of Stocks", AppTheme.AccentSuccess);

        mainLayout.Controls.Add(stockSaleRow, 0, 1);
        mainLayout.SetColumnSpan(stockSaleRow, 2);

        // Trend Chart Panel
        var trendPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12),
            Margin = new Padding(0, 10, 8, 0)
        };
        trendPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, trendPanel.Width - 1, trendPanel.Height - 1);
        };
        var lblTrendHeader = new Label
        {
            Text = "📈 Net Profit & Revenue Trend",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentSuccess,
            Dock = DockStyle.Top,
            Height = 26
        };
        _trendChart = new CartesianChart { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        trendPanel.Controls.Add(_trendChart);
        trendPanel.Controls.Add(lblTrendHeader);
        mainLayout.Controls.Add(trendPanel, 0, 2);

        // Right side for Products Charts
        var productsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 10, 0, 0)
        };
        productsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        productsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        var topPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 6)
        };
        topPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, topPanel.Width - 1, topPanel.Height - 1);
        };
        var lblTopHeader = new Label
        {
            Text = "🏆 Top 5 Best-Selling Products (Volume & Demand)",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Top,
            Height = 26
        };
        _topProductsChart = new CartesianChart { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        topPanel.Controls.Add(_topProductsChart);
        topPanel.Controls.Add(lblTopHeader);

        var lowPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12),
            Margin = new Padding(0, 6, 0, 0)
        };
        lowPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, lowPanel.Width - 1, lowPanel.Height - 1);
        };
        var lblLowHeader = new Label
        {
            Text = "⚠️ Slow-Moving Items (Needs Promotion / Restock Review)",
            Font = AppTheme.FontBodyBold,
            ForeColor = Color.FromArgb(244, 63, 94),
            Dock = DockStyle.Top,
            Height = 26
        };
        _lowProductsChart = new CartesianChart { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        lowPanel.Controls.Add(_lowProductsChart);
        lowPanel.Controls.Add(lblLowHeader);

        productsLayout.Controls.Add(topPanel, 0, 0);
        productsLayout.Controls.Add(lowPanel, 0, 1);
        mainLayout.Controls.Add(productsLayout, 1, 2);

        page.Controls.Add(mainLayout);
    }

    private Label CreateSummaryCard(TableLayoutPanel parent, int column, string title, Color color)
    {
        return CreateSummaryCard(parent, column, title, color, out _);
    }

    private Label CreateSummaryCard(TableLayoutPanel parent, int column, string title, Color color, out Panel cardPanel)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(3),
            Cursor = Cursors.Hand
        };
        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(color);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = title,
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.FontSmall,
            Location = new Point(12, 8),
            AutoSize = true
        };

        var lblValue = new Label
        {
            Text = "PKR 0.00",
            ForeColor = color,
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            Location = new Point(12, 30),
            AutoSize = true
        };

        card.Controls.Add(lblTitle);
        card.Controls.Add(lblValue);
        parent.Controls.Add(card, column, 0);
        
        cardPanel = card;
        return lblValue;
    }

    private static void BindCardToolTip(ToolTip tip, Label valLabel, Panel? cardPanel, string text)
    {
        tip.SetToolTip(valLabel, text);
        if (cardPanel != null)
        {
            tip.SetToolTip(cardPanel, text);
            foreach (Control c in cardPanel.Controls)
            {
                tip.SetToolTip(c, text);
            }
        }
    }

    private void BuildGridReportsTab(TabPage page)
    {
        var topBar = new Panel { Dock = DockStyle.Top, Height = 60, Padding = new Padding(10) };
        _cmbReportType = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Width = 200,
            Location = new Point(10, 15)
        };
        _cmbReportType.Items.AddRange(new string[] { "Daily Sales Report", "Profit Report", "Inventory Report", "Low Stock Report", "Warranty Expiry Report" });
        _cmbReportType.SelectedIndex = 0;
        _cmbReportType.SelectedIndexChanged += async (_, __) => await GenerateGridReportAsync();
        
        _lblGridSummary = new Label
        {
            AutoSize = true,
            Font = AppTheme.FontBodyBold,
            Location = new Point(230, 20),
            ForeColor = AppTheme.AccentPrimary
        };

        topBar.Controls.Add(_cmbReportType);
        topBar.Controls.Add(_lblGridSummary);

        _gridReports = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundDark,
            BorderStyle = BorderStyle.None,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 40 },
            ColumnHeadersHeight = 40,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                SelectionBackColor = AppTheme.NavyPrimary
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Padding = new Padding(10, 0, 10, 0)
            }
        };

        _inventoryKpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 82,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(10, 0, 10, 8),
            Visible = false
        };
        for (int i = 0; i < 4; i++)
            _inventoryKpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        _lblInvPurchaseValue = CreateSummaryCard(_inventoryKpiPanel, 0, "Total Purchase Value", AppTheme.AccentPrimary);
        _lblInvSaleValue     = CreateSummaryCard(_inventoryKpiPanel, 1, "Total Sale Value", AppTheme.AccentSuccess);
        _lblInvTotalStock    = CreateSummaryCard(_inventoryKpiPanel, 2, "Total Stock (Units)", AppTheme.AccentHover);
        _lblInvTotalSold     = CreateSummaryCard(_inventoryKpiPanel, 3, "Total Sold (Selected Period)", AppTheme.AccentWarning);

        page.Controls.Add(_gridReports);
        page.Controls.Add(_inventoryKpiPanel);
        page.Controls.Add(topBar);
    }

    private async Task GenerateDashboardAsync()
    {
        DateTime start = _dtpStart.Value.Date;
        DateTime end = _dtpEnd.Value.Date;
        var grouping = (ReportGroupingType)_cmbGrouping.SelectedIndex;

        var summary = await _reportService.GetDashboardSummaryAsync(start, end);
        _lblGrandTotal.Text      = UIHelper.FormatCurrency(summary.GrandTotal);
        _lblTotalExpenses.Text   = UIHelper.FormatCurrency(summary.AdjustedExpenses);
        _lblNetSales.Text        = UIHelper.FormatCurrency(summary.NetSales);
        _lblRawProfit.Text       = UIHelper.FormatCurrency(summary.RawProfit);
        _lblNetProfit.Text       = UIHelper.FormatCurrency(summary.NetProfit);
        _lblNetProfit.ForeColor  = summary.NetProfit >= 0 ? AppTheme.AccentSuccess : AppTheme.AccentDanger;
        _lblPendingExpenses.Text = UIHelper.FormatCurrency(summary.PendingExpenses);
        _lblCashSales.Text       = UIHelper.FormatCurrency(summary.NetCashInDrawer);
        _lblCardSales.Text       = UIHelper.FormatCurrency(summary.CardSales);
        _lblPendingAmount.Text   = UIHelper.FormatCurrency(summary.TotalPendingAmount);
        _lblTotalReceived.Text   = UIHelper.FormatCurrency(summary.TotalAmountReceived);

        // 1. Total Sales (New Bills) Tooltip
        string grossSalesTip =
            "🧾 Total Sales (New Bills in Period)\n" +
            "───────────────────────────\n" +
            $"Total New Bills Sold:    {UIHelper.FormatCurrency(summary.GrandTotal)}\n" +
            $"• Paid on New Bills:     {UIHelper.FormatCurrency(summary.NewBillsPaidAmount)}\n" +
            $"• Still Pending (Unpaid): {UIHelper.FormatCurrency(summary.TotalPendingAmount)}\n" +
            "───────────────────────────\n" +
            $"Old Pending Collected:   {UIHelper.FormatCurrency(summary.OldPendingRecoveredAmount)}\n" +
            $"Total Money Received:    {UIHelper.FormatCurrency(summary.TotalAmountReceived)}\n\n" +
            "Note: Old pending bills are excluded from Total Sales\nso monthly totals are never counted twice.";
        BindCardToolTip(_grossSalesToolTip, _lblGrandTotal, _grossSalesPanel, grossSalesTip);

        // 2. Product Profit Tooltip
        string productProfitTip =
            "📦 Product Profit (Before Shop Expenses)\n" +
            "───────────────────────────\n" +
            "Selling Price − Purchase Cost of items sold in period.\n" +
            $"Product Profit:   {UIHelper.FormatCurrency(summary.RawProfit)}\n" +
            $"Paid Expenses:   -{UIHelper.FormatCurrency(summary.AdjustedExpenses)}\n" +
            "───────────────────────────\n" +
            $"Final Profit:     {UIHelper.FormatCurrency(summary.NetProfit)}";
        BindCardToolTip(_profitToolTip, _lblRawProfit, _rawProfitPanel, productProfitTip);

        // 3. Final Profit (After Exp) Tooltip
        string finalProfitExplain = summary.NetProfit < 0
            ? "⚠ MINUS: Paid Expenses in this period are higher than\nProduct Profit. Check 'This Month' for overall profit after\nlarge one-day expenses (e.g., rent or salaries)."
            : "✓ PLUS: Product Profit covered all Paid Expenses\nwith remaining clean profit.";
        string finalProfitTip =
            "💎 Final Profit (After Paid Expenses)\n" +
            "───────────────────────────\n" +
            $"Product Profit:   {UIHelper.FormatCurrency(summary.RawProfit)}\n" +
            $"Paid Expenses:   -{UIHelper.FormatCurrency(summary.AdjustedExpenses)}\n" +
            "───────────────────────────\n" +
            $"Final Profit:     {UIHelper.FormatCurrency(summary.NetProfit)}\n\n" +
            finalProfitExplain;
        BindCardToolTip(_profitToolTip, _lblNetProfit, _netProfitPanel, finalProfitTip);

        // 4. Cash in Hand (Net) Tooltip
        var oldCash = summary.ClearedPendingDetails?.Where(d => d.PaymentMethod == PaymentMethod.Cash).Sum(d => d.Amount) ?? 0m;
        var newCash = Math.Max(0m, summary.CashSales - oldCash);
        string cashDrawerTip =
            "💵 Cash in Hand (Physical Drawer)\n" +
            "───────────────────────────\n" +
            $"New Bills Cash:       {UIHelper.FormatCurrency(newCash)}\n" +
            $"Old Pending (Cash):   {UIHelper.FormatCurrency(oldCash)}\n" +
            $"Total Cash Received:  {UIHelper.FormatCurrency(summary.CashSales)}\n" +
            $"Paid Expenses:       -{UIHelper.FormatCurrency(summary.AdjustedExpenses)}\n" +
            "───────────────────────────\n" +
            $"Cash in Hand (Net):   {UIHelper.FormatCurrency(summary.NetCashInDrawer)}\n\n" +
            "Note: Online & Pending amounts are not physical cash.";
        BindCardToolTip(_cashDrawerToolTip, _lblCashSales, _cashDrawerPanel, cashDrawerTip);

        // 5. Online / Bank Received Tooltip
        var oldOnline = summary.ClearedPendingDetails?.Where(d => d.PaymentMethod == PaymentMethod.Card).Sum(d => d.Amount) ?? 0m;
        var newOnline = Math.Max(0m, summary.CardSales - oldOnline);
        if (summary.OnlineBreakdown != null)
        {
            var ob = summary.OnlineBreakdown;
            string breakdownTip =
                "💳 Online / Bank Received Breakdown\n" +
                "───────────────────────────\n" +
                $"New Bills Online:  {UIHelper.FormatCurrency(newOnline)}\n" +
                $"Old Pending Online:{UIHelper.FormatCurrency(oldOnline)}\n" +
                "───────────────────────────\n" +
                $"📱 EasyPaisa:      {UIHelper.FormatCurrency(ob.EasyPaisa)}\n" +
                $"📱 JazzCash:       {UIHelper.FormatCurrency(ob.JazzCash)}\n" +
                $"🏦 Bank Transfer:  {UIHelper.FormatCurrency(ob.Bank)}\n" +
                $"💳 Card / POS:     {UIHelper.FormatCurrency(ob.Card)}\n" +
                $"🌐 Other Online:   {UIHelper.FormatCurrency(ob.Other)}\n" +
                "───────────────────────────\n" +
                $"💰 Total Online:   {UIHelper.FormatCurrency(ob.Total)}";
            BindCardToolTip(_onlineBreakdownToolTip, _lblCardSales, _cardOnlineSalesPanel, breakdownTip);
        }

        // 6. Total Money Received Tooltip
        var totalTipSb = new System.Text.StringBuilder();
        totalTipSb.AppendLine("💰 Total Money Received (Cash + Online)");
        totalTipSb.AppendLine("───────────────────────────");
        totalTipSb.AppendLine($"Total Sales (New Bills): {UIHelper.FormatCurrency(summary.GrandTotal)}");
        totalTipSb.AppendLine($"Still Pending (Unpaid): -{UIHelper.FormatCurrency(summary.TotalPendingAmount)}");
        totalTipSb.AppendLine($"Paid on New Bills:       {UIHelper.FormatCurrency(summary.NewBillsPaidAmount)}");
        totalTipSb.AppendLine($"Old Pending Collected:  +{UIHelper.FormatCurrency(summary.OldPendingRecoveredAmount)}");
        totalTipSb.AppendLine("───────────────────────────");
        totalTipSb.AppendLine($"Total Money Received:    {UIHelper.FormatCurrency(summary.TotalAmountReceived)}");
        totalTipSb.AppendLine($"(Cash: {UIHelper.FormatCurrency(summary.CashSales)} | Online: {UIHelper.FormatCurrency(summary.CardSales)})");

        if (summary.ClearedPendingDetails != null && summary.ClearedPendingDetails.Count > 0)
        {
            totalTipSb.AppendLine();
            totalTipSb.AppendLine("Prior-Day Pending Bills Cleared:");
            int shown = 0;
            foreach (var d in summary.ClearedPendingDetails.Take(12))
            {
                totalTipSb.AppendLine($"• {d.CustomerName} ({d.InvoiceNumber}) | Bill: {d.OriginalSaleDate:dd MMM} → Cleared: {d.PaidAt:dd MMM} | {UIHelper.FormatCurrency(d.Amount)} ({d.PaymentMethod})");
                shown++;
            }
            if (summary.ClearedPendingDetails.Count > shown)
            {
                totalTipSb.AppendLine($"  ...and {summary.ClearedPendingDetails.Count - shown} more");
            }
        }
        BindCardToolTip(_totalReceivedToolTip, _lblTotalReceived, _totalReceivedPanel, totalTipSb.ToString().TrimEnd());

        var profitRows = (await _reportService.GetDailyProfitReportAsync(start, end)).ToList();
        int totalStockSoldQty = profitRows.Sum(p => p.ItemsSold);
        decimal totalStockSoldValue = profitRows.Sum(p => p.Revenue);
        if (_lblStockSoldQty != null) _lblStockSoldQty.Text = $"{totalStockSoldQty:N0} Units";
        if (_lblStockSoldValue != null) _lblStockSoldValue.Text = UIHelper.FormatCurrency(totalStockSoldValue);

        var chartPrimaryText = AppTheme.IsDarkMode ? new SKColor(232, 220, 200) : new SKColor(31, 42, 68);
        var chartSecondaryText = AppTheme.IsDarkMode ? new SKColor(184, 180, 172) : new SKColor(82, 96, 117);
        var chartGridSep = AppTheme.IsDarkMode ? new SKColor(53, 69, 107, 140) : new SKColor(226, 232, 240, 100);
        var chartStroke = AppTheme.IsDarkMode ? new SKColor(196, 174, 140) : new SKColor(31, 42, 68);

        var trendData = (await _reportService.GetProfitTrendAsync(start, end, grouping)).ToList();
        _trendChart.AnimationsSpeed = TimeSpan.Zero;
        _trendChart.Series = new ISeries[]
        {
            new LineSeries<decimal>
            {
                Values = trendData.Select(t => t.Profit).ToArray(),
                Name = "Net Profit (PKR)",
                Fill = new SolidColorPaint(new SKColor(232, 220, 200, 140)), // Warm Beige (#E8DCC8)
                Stroke = new SolidColorPaint(new SKColor(196, 174, 140)) { StrokeThickness = 3 },
                GeometrySize = 9,
                GeometryFill = new SolidColorPaint(new SKColor(232, 220, 200)),
                GeometryStroke = new SolidColorPaint(chartStroke) { StrokeThickness = 2.5f }
            }
        };
        _trendChart.XAxes = new[]
        {
            new Axis
            {
                Labels = trendData.Select(t => t.Label).ToArray(),
                LabelsPaint = new SolidColorPaint(chartSecondaryText),
                TextSize = 11,
                SeparatorsPaint = new SolidColorPaint(chartGridSep)
            }
        };
        _trendChart.YAxes = new[]
        {
            new Axis
            {
                Labeler = val => "PKR " + val.ToString("N0"),
                LabelsPaint = new SolidColorPaint(chartSecondaryText),
                TextSize = 11,
                SeparatorsPaint = new SolidColorPaint(chartGridSep)
            }
        };

        var topProductsRaw = (await _reportService.GetTopSellingProductsAsync(start, end, 5)).ToList();
        // Reverse so #1 is at the top bar in LiveCharts RowSeries
        var topProducts = topProductsRaw.OrderBy(p => p.TotalQuantitySold).ToList();
        _topProductsChart.AnimationsSpeed = TimeSpan.Zero;
        _topProductsChart.TooltipPosition = LiveChartsCore.Measure.TooltipPosition.Hidden;
        _topProductsChart.Series = new ISeries[]
        {
            new RowSeries<int>
            {
                Values = topProducts.Select(p => p.TotalQuantitySold).ToArray(),
                Name = "Units Sold",
                Fill = new SolidColorPaint(new SKColor(232, 220, 200)), // Warm Beige (#E8DCC8)
                Stroke = new SolidColorPaint(chartStroke) { StrokeThickness = 1.5f },
                DataLabelsPaint = new SolidColorPaint(chartPrimaryText),
                DataLabelsPosition = LiveChartsCore.Measure.DataLabelsPosition.End,
                DataLabelsFormatter = point => $"{point.Model} Pcs",
                DataLabelsSize = 12
            }
        };
        _topProductsChart.YAxes = new[]
        {
            new Axis
            {
                Labels = topProducts.Select(p => p.ProductName).ToArray(),
                LabelsPaint = new SolidColorPaint(new SKColor(15, 23, 42)), // Crisp dark text
                TextSize = 13,
                SeparatorsPaint = null
            }
        };
        _topProductsChart.XAxes = new[]
        {
            new Axis
            {
                MinStep = 1,
                Labeler = val => val >= 0 ? val.ToString("N0") : "",
                LabelsPaint = new SolidColorPaint(new SKColor(71, 85, 105)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(226, 232, 240, 100))
            }
        };

        var lowProductsRaw = (await _reportService.GetLowSellingProductsAsync(start, end, 5)).ToList();
        // Order descending so slowest mover (#1 lowest) is at the top bar in LiveCharts RowSeries
        var lowProducts = lowProductsRaw.OrderByDescending(p => p.TotalQuantitySold).ToList();
        _lowProductsChart.AnimationsSpeed = TimeSpan.Zero;
        _lowProductsChart.TooltipPosition = LiveChartsCore.Measure.TooltipPosition.Hidden;
        _lowProductsChart.Series = new ISeries[]
        {
            new RowSeries<int>
            {
                Values = lowProducts.Select(p => p.TotalQuantitySold).ToArray(),
                Name = "Units Sold",
                Fill = new SolidColorPaint(new SKColor(201, 179, 140)), // Muted Warm Beige
                Stroke = new SolidColorPaint(chartStroke) { StrokeThickness = 1.5f },
                DataLabelsPaint = new SolidColorPaint(chartPrimaryText),
                DataLabelsPosition = LiveChartsCore.Measure.DataLabelsPosition.End,
                DataLabelsFormatter = point => $"{point.Model} Pcs",
                DataLabelsSize = 12
            }
        };
        _lowProductsChart.YAxes = new[]
        {
            new Axis
            {
                Labels = lowProducts.Select(p => p.ProductName).ToArray(),
                LabelsPaint = new SolidColorPaint(new SKColor(15, 23, 42)), // Crisp dark text
                TextSize = 13,
                SeparatorsPaint = null
            }
        };
        _lowProductsChart.XAxes = new[]
        {
            new Axis
            {
                MinStep = 1,
                Labeler = val => val >= 0 ? val.ToString("N0") : "",
                LabelsPaint = new SolidColorPaint(new SKColor(71, 85, 105)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(226, 232, 240, 100))
            }
        };
    }

    private async Task GenerateGridReportAsync()
    {
        DateTime start = _dtpStart.Value.Date;
        DateTime end = _dtpEnd.Value.Date;
        int reportIndex = _cmbReportType.SelectedIndex;

        _gridReports.DataSource = null;
        _lblGridSummary.Text = "";
        _inventoryKpiPanel.Visible = (reportIndex == 2);

        if (reportIndex == 0) // Daily Sales
        {
            var data = await _reportService.GetDailySalesReportAsync(start, end);
            var list = data.ToList();
            _gridReports.DataSource = list;
            _lblGridSummary.Text = $"Total Invoices: {list.Sum(x => x.TotalInvoices)} | Net Sales: {UIHelper.FormatCurrency(list.Sum(x => x.NetAmount))}";
            if (_gridReports.Columns["Date"] != null) _gridReports.Columns["Date"].DefaultCellStyle.Format = "dd MMM yyyy";
            FormatCurrencyColumns("TotalSales", "TotalDiscount", "TotalTax", "NetAmount", "CashSales", "CardSales");
        }
        else if (reportIndex == 1) // Profit
        {
            var data = await _reportService.GetDailyProfitReportAsync(start, end);
            var list = data.ToList();
            _gridReports.DataSource = list;
            _lblGridSummary.Text = $"Total Profit: {UIHelper.FormatCurrency(list.Sum(x => x.Profit))}";
            if (_gridReports.Columns["Date"] != null) _gridReports.Columns["Date"].DefaultCellStyle.Format = "dd MMM yyyy";
            FormatCurrencyColumns("Revenue", "Cost", "Profit");
        }
        else if (reportIndex == 2) // Inventory
        {
            var data = (await _reportService.GetInventoryReportAsync()).ToList();
            var soldInPeriod = (await _reportService.GetDailyProfitReportAsync(start, end)).Sum(p => p.ItemsSold);

            decimal totalPurchaseValue = data.Sum(x => x.TotalValue);
            decimal totalSaleValue = data.Sum(x => x.SaleValue);
            int totalStock = data.Sum(x => Math.Max(0, x.CurrentStock));

            _lblInvPurchaseValue.Text = UIHelper.FormatCurrency(totalPurchaseValue);
            _lblInvSaleValue.Text = UIHelper.FormatCurrency(totalSaleValue);
            _lblInvTotalStock.Text = totalStock.ToString("N0");
            _lblInvTotalSold.Text = soldInPeriod.ToString("N0");
            _lblGridSummary.Text = $"Products: {data.Count:N0} | Purchase Value: {UIHelper.FormatCurrency(totalPurchaseValue)} | Sale Value: {UIHelper.FormatCurrency(totalSaleValue)}";

            _gridReports.DataSource = data;
            if (_gridReports.Columns["PurchasePrice"] != null) _gridReports.Columns["PurchasePrice"].HeaderText = "Purchase Price";
            if (_gridReports.Columns["SellingPrice"] != null) _gridReports.Columns["SellingPrice"].HeaderText = "Selling Price";
            if (_gridReports.Columns["TotalValue"] != null) _gridReports.Columns["TotalValue"].HeaderText = "Purchase Value";
            if (_gridReports.Columns["SaleValue"] != null) _gridReports.Columns["SaleValue"].HeaderText = "Sale Value";
            FormatCurrencyColumns("PurchasePrice", "SellingPrice", "TotalValue", "SaleValue");
        }
        else if (reportIndex == 3) // Low Stock
        {
            var data = await _reportService.GetLowStockReportAsync();
            _gridReports.DataSource = data.ToList();
            if (_gridReports.Columns["TotalValue"] != null) _gridReports.Columns["TotalValue"].HeaderText = "Purchase Value";
            if (_gridReports.Columns["SaleValue"] != null) _gridReports.Columns["SaleValue"].HeaderText = "Sale Value";
            FormatCurrencyColumns("PurchasePrice", "SellingPrice", "TotalValue", "SaleValue");
        }
        else if (reportIndex == 4) // Warranty Expiry
        {
            using (var scope = _serviceProvider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<POSBilling.Data.Context.POSBillingDbContext>();
                var items = await db.SaleItems
                    .Include(si => si.Sale)
                    .ThenInclude(s => s!.Customer)
                    .Include(si => si.Product)
                    .Where(si => si.WarrantyExpiresAt != null)
                    .OrderBy(si => si.WarrantyExpiresAt)
                    .Select(si => new
                    {
                        Invoice = si.Sale!.InvoiceNumber,
                        Product = si.Product!.Name,
                        Customer = si.Sale.Customer != null ? si.Sale.Customer.Name : "Walk-in Customer",
                        SaleDate = si.Sale.SaleDate,
                        WarrantyDays = si.WarrantyDays,
                        ExpiryDate = si.WarrantyExpiresAt,
                        Status = si.WarrantyExpiresAt >= DateTime.Now ? "Active" : "Expired"
                    })
                    .ToListAsync();

                _gridReports.DataSource = items;
                _lblGridSummary.Text = $"Total Warranted Items: {items.Count} | Active: {items.Count(x => x.Status == "Active")} | Expired: {items.Count(x => x.Status == "Expired")}";
                if (_gridReports.Columns["SaleDate"] != null) _gridReports.Columns["SaleDate"].DefaultCellStyle.Format = "dd MMM yyyy";
                if (_gridReports.Columns["ExpiryDate"] != null) _gridReports.Columns["ExpiryDate"].DefaultCellStyle.Format = "dd MMM yyyy";
            }
        }
    }

    private void FormatCurrencyColumns(params string[] colNames)
    {
        foreach (var name in colNames)
        {
            if (_gridReports.Columns[name] != null)
            {
                _gridReports.Columns[name].DefaultCellStyle.Format = "N2";
                _gridReports.Columns[name].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private void BuildSalesmenTab(TabPage page)
    {
        var outerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(10)
        };
        outerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F)); // Top: Overview chart and grid
        outerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F)); // Bottom: Trend line chart

        var topLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        topLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // Left Chart Panel (Overview)
        var chartPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = AppTheme.BackgroundCard };
        var lblChartTitle = new Label { Text = "Sales Revenue by Salesman (Overview)", Dock = DockStyle.Top, Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextPrimary, Height = 25 };
        _salesmenChart = new CartesianChart { Dock = DockStyle.Fill };
        chartPanel.Controls.Add(lblChartTitle);
        chartPanel.Controls.Add(_salesmenChart);
        topLayout.Controls.Add(chartPanel, 0, 0);

        // Right Grid Panel
        var gridPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = AppTheme.BackgroundCard, Margin = new Padding(10, 0, 0, 0) };
        var lblGridTitle = new Label { Text = "Salesmen Numbers & Estimated Commissions", Dock = DockStyle.Top, Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextPrimary, Height = 25 };
        
        _gridSalesmen = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 35 },
            ColumnHeadersHeight = 35,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent
            }
        };
        _gridSalesmen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Salesman", HeaderText = "Salesman Name", FillWeight = 30 });
        _gridSalesmen.Columns.Add(new DataGridViewTextBoxColumn { Name = "SalesCount", HeaderText = "Sales Count", FillWeight = 15 });
        _gridSalesmen.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalSales", HeaderText = "Total Sales Amount", FillWeight = 25 });
        _gridSalesmen.Columns.Add(new DataGridViewTextBoxColumn { Name = "CommRate",   HeaderText = "Comm Rate", FillWeight = 12 });
        _gridSalesmen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Commission", HeaderText = "Est. Commission", FillWeight = 18 });

        gridPanel.Controls.Add(lblGridTitle);
        gridPanel.Controls.Add(_gridSalesmen);
        topLayout.Controls.Add(gridPanel, 1, 0);

        // Bottom Trend Chart Panel
        var trendPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = AppTheme.BackgroundCard, Margin = new Padding(0, 10, 0, 0) };
        var lblTrendTitle = new Label { Text = "Salesmen Performance Comparison Trend (Daily/Weekly/Monthly)", Dock = DockStyle.Top, Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextPrimary, Height = 25 };
        _salesmenTrendChart = new CartesianChart { Dock = DockStyle.Fill };
        trendPanel.Controls.Add(lblTrendTitle);
        trendPanel.Controls.Add(_salesmenTrendChart);

        outerLayout.Controls.Add(topLayout, 0, 0);
        outerLayout.Controls.Add(trendPanel, 0, 1);

        page.Controls.Add(outerLayout);
    }

    private static DateTime GetStartOfWeek(DateTime dt)
    {
        int diff = (7 + (dt.DayOfWeek - DayOfWeek.Monday)) % 7;
        return dt.AddDays(-1 * diff).Date;
    }

    private async Task GenerateSalesmenReportAsync()
    {
        try
        {
            DateTime start = _dtpStart.Value.Date;
            DateTime end = _dtpEnd.Value.Date.AddDays(1).AddTicks(-1);

            using (var scope = _serviceProvider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<POSBilling.Data.Context.POSBillingDbContext>();
                
                // Fetch all valid (non-cancelled, non-returned) sales within date range including Salesman
                var sales = await db.Sales
                    .AsNoTracking()
                    .Include(s => s.Salesman)
                    .Include(s => s.SaleItems)
                        .ThenInclude(si => si.Product)
                    .Where(s => s.SaleDate >= start && s.SaleDate <= end &&
                                s.Status != Common.Enums.SaleStatus.Cancelled &&
                                s.Status != Common.Enums.SaleStatus.Returned)
                    .ToListAsync();

                // Group by salesman using shared CommissionCalculator (single source of truth)
                var grouped = sales
                    .GroupBy(s => new
                    {
                        Id = s.SalesmanId ?? 0,
                        Name = s.Salesman?.Name ?? "— Direct/Walk-in —",
                        Rate = s.Salesman?.CommissionRate ?? 0m,
                        Basis = s.Salesman?.CommissionBasis ?? Common.Enums.CommissionBasis.PercentOfSale
                    })
                    .Select(g =>
                    {
                        var calc = POSBilling.Business.Helpers.CommissionCalculator.Calculate(g, g.Key.Rate, g.Key.Basis);
                        return new
                        {
                            SalesmanId = g.Key.Id,
                            SalesmanName = g.Key.Name,
                            SalesCount = g.Count(),
                            TotalSalesAmount = g.Sum(s => s.TotalAmount),
                            CommissionRate = g.Key.Rate,
                            CommissionBasis = g.Key.Basis,
                            EstimatedCommission = g.Key.Id > 0 ? calc.CommissionAmount : 0m
                        };
                    })
                    .OrderByDescending(x => x.TotalSalesAmount)
                    .ToList();

                // Update Grid
                _gridSalesmen.Rows.Clear();
                foreach (var x in grouped)
                {
                    string rateDisplay = x.SalesmanId > 0
                        ? POSBilling.Business.Helpers.CommissionCalculator.FormatRateDisplay(x.CommissionRate, x.CommissionBasis)
                        : "—";
                    _gridSalesmen.Rows.Add(
                        x.SalesmanName,
                        x.SalesCount,
                        UIHelper.FormatCurrency(x.TotalSalesAmount),
                        rateDisplay,
                        UIHelper.FormatCurrency(x.EstimatedCommission)
                    );
                }

                // Update Overview Bar Chart
                var smPrimaryText = AppTheme.IsDarkMode ? new SKColor(232, 220, 200) : new SKColor(31, 42, 68);
                var smSecondaryText = AppTheme.IsDarkMode ? new SKColor(184, 180, 172) : new SKColor(82, 96, 117);
                var smStroke = AppTheme.IsDarkMode ? new SKColor(196, 174, 140) : new SKColor(31, 42, 68);

                _salesmenChart.Series = new ISeries[]
                {
                    new RowSeries<double>
                    {
                        Values = grouped.Select(x => (double)x.TotalSalesAmount).ToArray(),
                        Name = "Total Revenue Generated",
                        Fill = new SolidColorPaint(new SKColor(232, 220, 200)), // Warm Beige (#E8DCC8)
                        Stroke = new SolidColorPaint(smStroke) { StrokeThickness = 1.5f },
                        DataLabelsPaint = new SolidColorPaint(smPrimaryText),
                        DataLabelsPosition = LiveChartsCore.Measure.DataLabelsPosition.End
                    }
                };
                _salesmenChart.YAxes = new[]
                {
                    new Axis
                    {
                        Labels = grouped.Select(x => x.SalesmanName).ToArray(),
                        LabelsPaint = new SolidColorPaint(smSecondaryText)
                    }
                };

                // ====== Trend calculation grouping ======
                var grouping = (ReportGroupingType)_cmbGrouping.SelectedIndex;
                
                // Group each sale by date point
                var trendSales = sales.Select(s => {
                    DateTime groupDate = s.SaleDate.Date;
                    if (grouping == ReportGroupingType.Weekly)
                        groupDate = GetStartOfWeek(s.SaleDate);
                    else if (grouping == ReportGroupingType.Monthly)
                        groupDate = new DateTime(s.SaleDate.Year, s.SaleDate.Month, 1);

                    return new {
                        SalesmanName = s.Salesman?.Name ?? "— Direct/Walk-in —",
                        Date = groupDate,
                        Amount = s.TotalAmount
                    };
                }).ToList();

                // Get distinct date points in sorted order
                var datePoints = trendSales.Select(x => x.Date).Distinct().OrderBy(d => d).ToList();

                // Format labels based on date grouping
                string[] trendLabels;
                if (grouping == ReportGroupingType.Daily)
                    trendLabels = datePoints.Select(d => d.ToString("dd MMM")).ToArray();
                else if (grouping == ReportGroupingType.Weekly)
                    trendLabels = datePoints.Select(d => d.ToString("yyyy-MM-dd")).ToArray();
                else
                    trendLabels = datePoints.Select(d => d.ToString("MMM yyyy")).ToArray();

                // Generate a series for each salesman
                var salesmenNames = trendSales.Select(x => x.SalesmanName).Distinct().ToList();
                var seriesList = new List<ISeries>();

                // Define some colors for the lines
                var colors = new SKColor[] {
                    new SKColor(31, 42, 68),    // Deep Navy (#1F2A44)
                    new SKColor(201, 179, 140), // Warm Beige (#C9B38C)
                    new SKColor(82, 96, 117),   // Slate Navy
                    new SKColor(168, 145, 108), // Antique Gold-Beige
                    new SKColor(52, 73, 94),    // Steel Navy
                    new SKColor(218, 202, 176), // Soft Sand
                    new SKColor(100, 116, 139), // Cool Slate
                    new SKColor(140, 120, 88)   // Bronze Beige
                };

                int colorIdx = 0;
                foreach (var name in salesmenNames)
                {
                    var nameSales = trendSales.Where(x => x.SalesmanName == name).ToList();
                    var values = new List<double>();

                    foreach (var date in datePoints)
                    {
                        var amt = (double)nameSales.Where(x => x.Date == date).Sum(x => x.Amount);
                        values.Add(amt);
                    }

                    var color = colors[colorIdx % colors.Length];
                    colorIdx++;

                    seriesList.Add(new LineSeries<double>
                    {
                        Values = values.ToArray(),
                        Name = name,
                        Fill = null,
                        Stroke = new SolidColorPaint(color) { StrokeThickness = 3 },
                        GeometrySize = 8,
                        GeometryStroke = new SolidColorPaint(color) { StrokeThickness = 2 }
                    });
                }

                _salesmenTrendChart.Series = seriesList.ToArray();
                _salesmenTrendChart.XAxes = new[]
                {
                    new Axis
                    {
                        Labels = trendLabels,
                        LabelsPaint = new SolidColorPaint(smSecondaryText)
                    }
                };
                _salesmenTrendChart.YAxes = new[] { new Axis { LabelsPaint = new SolidColorPaint(smSecondaryText) } };
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to generate salesmen performance report: {ex.Message}");
        }
    }
}
