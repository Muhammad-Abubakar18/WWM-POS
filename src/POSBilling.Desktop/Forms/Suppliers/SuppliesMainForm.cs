using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SuppliesMainForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISupplyService _supplyService;
    private readonly IBillOcrEngine _ocrEngine;

    // UI Top KPI Cards
    private Label _lblKpiTotalPayable = null!;
    private Label _lblKpiImports = null!;
    private Label _lblKpiExports = null!;
    private Label _lblKpiOverdue = null!;

    private TabControl _tabControl = null!;

    // Tab 1: Imports
    private DataGridView _gridImports = null!;
    private TextBox _txtImportSearch = null!;
    private ComboBox _cboImportPayFilter = null!;
    private List<SupplyShipmentDto> _allImports = new();

    // Tab 2: Import History
    private DataGridView _gridImportHistory = null!;
    private TextBox _txtImportHistorySearch = null!;
    private List<SupplyHistoryLogDto> _importLogs = new();

    // Tab 3: Exports
    private DataGridView _gridExports = null!;
    private TextBox _txtExportSearch = null!;
    private List<SupplyShipmentDto> _allExports = new();

    // Tab 4: Export History
    private DataGridView _gridExportHistory = null!;
    private TextBox _txtExportHistorySearch = null!;
    private List<SupplyHistoryLogDto> _exportLogs = new();

    public SuppliesMainForm(IServiceProvider serviceProvider, int initialTabIndex = 0)
    {
        _serviceProvider = serviceProvider;
        _supplyService = serviceProvider.GetRequiredService<ISupplyService>();
        _ocrEngine = serviceProvider.GetRequiredService<IBillOcrEngine>();

        InitializeComponent();
        if (initialTabIndex > 0 && initialTabIndex < _tabControl.TabPages.Count)
        {
            _tabControl.SelectedIndex = initialTabIndex;
        }

        _ = RefreshAllDataAsync();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Import & Export Supply Consignments";
        Size = new Size(1350, 850);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.BackgroundDark
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));  // Header
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100)); // KPI Cards
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Main Tabs

        // 1. Header (Cleaned: AI Scanner is placed inside Import tab)
        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 10, 20, 10)
        };

        var lblTitle = new Label
        {
            Text = "📥 Inward Import & 📤 Outward Export Consignments",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(20, 12)
        };
        var lblSubtitle = new Label
        {
            Text = "Procurement inventory sync, multi-variant tracking, payments & historical audit ledger.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(22, 42)
        };

        var btnRefresh = new Button
        {
            Text = "🔄 Refresh Data",
            Size = new Size(140, 42),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(header.Width - 160, 14),
            Cursor = Cursors.Hand
        };
        btnRefresh.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnRefresh.Click += async (s, e) => await RefreshAllDataAsync();

        header.Controls.AddRange(new Control[] { lblTitle, lblSubtitle, btnRefresh });

        // 2. KPI Summary Bar
        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(20, 10, 20, 10),
            BackColor = AppTheme.BackgroundDark
        };
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

        _lblKpiTotalPayable = new Label { Text = "Rs. 0.00", Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = AppTheme.AccentDanger, AutoSize = true };
        _lblKpiImports = new Label { Text = "0 Inward (Rs. 0)", Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, AutoSize = true };
        _lblKpiExports = new Label { Text = "0 Outward (Rs. 0)", Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = AppTheme.AccentPrimary, AutoSize = true };
        _lblKpiOverdue = new Label { Text = "0 Bills Overdue", Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = AppTheme.AccentWarning, AutoSize = true };

        kpiPanel.Controls.Add(BuildKpiCard("💳 Total Accounts Payable", _lblKpiTotalPayable, AppTheme.AccentDanger), 0, 0);
        kpiPanel.Controls.Add(BuildKpiCard("📥 Inward Imports", _lblKpiImports, AppTheme.AccentSuccess), 1, 0);
        kpiPanel.Controls.Add(BuildKpiCard("📤 Outward Exports", _lblKpiExports, AppTheme.AccentPrimary), 2, 0);
        kpiPanel.Controls.Add(BuildKpiCard("⏰ Due / Overdue Alerts", _lblKpiOverdue, AppTheme.AccentWarning), 3, 0);

        // 3. Tab Control (Import, Import History, Export, Export History)
        _tabControl = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(16, 8),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold)
        };

        var tabImports = new TabPage("📥 Import");
        tabImports.BackColor = AppTheme.BackgroundDark;
        BuildImportsTab(tabImports);

        var tabImportHistory = new TabPage("📜 Import History");
        tabImportHistory.BackColor = AppTheme.BackgroundDark;
        BuildImportHistoryTab(tabImportHistory);

        var tabExports = new TabPage("📤 Export");
        tabExports.BackColor = AppTheme.BackgroundDark;
        BuildExportsTab(tabExports);

        var tabExportHistory = new TabPage("📜 Export History");
        tabExportHistory.BackColor = AppTheme.BackgroundDark;
        BuildExportHistoryTab(tabExportHistory);

        _tabControl.TabPages.AddRange(new TabPage[] { tabImports, tabImportHistory, tabExports, tabExportHistory });

        rootLayout.Controls.Add(header, 0, 0);
        rootLayout.Controls.Add(kpiPanel, 0, 1);
        rootLayout.Controls.Add(_tabControl, 0, 2);

        Controls.Add(rootLayout);
    }

    private Control BuildKpiCard(string title, Label valueLabel, Color accentColor)
    {
        var pnl = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(6),
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14, 10, 14, 10)
        };
        pnl.Paint += (s, e) =>
        {
            using var p = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            using var brush = new SolidBrush(accentColor);
            e.Graphics.FillRectangle(brush, 0, 0, 5, pnl.Height);
        };

        var lblT = new Label
        {
            Text = title,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(12, 8)
        };
        valueLabel.Location = new Point(12, 32);

        pnl.Controls.AddRange(new Control[] { lblT, valueLabel });
        return pnl;
    }

    // ── Tab 1: Imports (Includes AI Bill Scanner) ──────────────────────────────
    private void BuildImportsTab(TabPage page)
    {
        var topBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = AppTheme.BackgroundDark, Padding = new Padding(10) };

        _txtImportSearch = new TextBox
        {
            PlaceholderText = "🔍 Search Ref/Invoice #, Party...",
            Size = new Size(280, 32),
            Location = new Point(10, 10),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _txtImportSearch.TextChanged += (s, e) => FilterImports();

        _cboImportPayFilter = new ComboBox
        {
            Location = new Point(300, 10),
            Size = new Size(160, 32),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        _cboImportPayFilter.Items.AddRange(new object[] { "All Payments", "Unpaid / Due", "Partial", "Fully Paid" });
        _cboImportPayFilter.SelectedIndex = 0;
        _cboImportPayFilter.SelectedIndexChanged += (s, e) => FilterImports();

        var btnNewImport = new Button
        {
            Text = "＋ New Import Consignment",
            Size = new Size(220, 34),
            BackColor = AppTheme.AccentSuccess,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Location = new Point(475, 8),
            Cursor = Cursors.Hand
        };
        btnNewImport.FlatAppearance.BorderSize = 0;
        btnNewImport.Click += async (s, e) => await OpenShipmentDialogAsync(null, SupplyType.Import);

        var btnScanOcrTab = new Button
        {
            Text = "🤖 AI Bill Scanner (RapidOCR)",
            Size = new Size(230, 34),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Location = new Point(705, 8),
            Cursor = Cursors.Hand
        };
        btnScanOcrTab.FlatAppearance.BorderSize = 0;
        btnScanOcrTab.Click += BtnAiScan_Click;

        topBar.Controls.AddRange(new Control[] { _txtImportSearch, _cboImportPayFilter, btnNewImport, btnScanOcrTab });

        _gridImports = CreateStyledGrid();
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Visible = false });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "InvoiceNumber", HeaderText = "Invoice / Ref #", FillWeight = 18 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "OrderDate", HeaderText = "Date", FillWeight = 15 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "PartyName", HeaderText = "Supplier / Party", FillWeight = 24 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "ItemCount", HeaderText = "Items", FillWeight = 10 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalAmount", HeaderText = "Grand Total", FillWeight = 16 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "PaidAmount", HeaderText = "Paid", FillWeight = 14 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "RemainingAmount", HeaderText = "Balance Due", FillWeight = 16 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "PaymentStatus", HeaderText = "Payment Status", FillWeight = 16 });
        _gridImports.Columns.Add(new DataGridViewTextBoxColumn { Name = "ShipmentStatus", HeaderText = "Shipment Status", FillWeight = 16 });
        _gridImports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnPrint", HeaderText = "Print", Text = "🖨️ Receipt", UseColumnTextForButtonValue = true, FillWeight = 14, FlatStyle = FlatStyle.Flat });
        _gridImports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnEdit", HeaderText = "Edit", Text = "✏️ Edit", UseColumnTextForButtonValue = true, FillWeight = 12, FlatStyle = FlatStyle.Flat });
        _gridImports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnPay", HeaderText = "Pay", Text = "💵 Pay", UseColumnTextForButtonValue = true, FillWeight = 12, FlatStyle = FlatStyle.Flat });
        _gridImports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnLogs", HeaderText = "Logs", Text = "📜 Logs", UseColumnTextForButtonValue = true, FillWeight = 12, FlatStyle = FlatStyle.Flat });
        _gridImports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnDelete", HeaderText = "Delete", Text = "🗑️ Del", UseColumnTextForButtonValue = true, FillWeight = 12, FlatStyle = FlatStyle.Flat });

        _gridImports.CellContentClick += GridImports_CellContentClick;
        _gridImports.CellFormatting += GridImports_CellFormatting;

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = AppTheme.BackgroundDark };
        container.Controls.Add(_gridImports);

        page.Controls.Add(container);
        page.Controls.Add(topBar);
    }

    // ── Tab 3: Import History ─────────────────────────────────────────────────
    private void BuildImportHistoryTab(TabPage page)
    {
        var topBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = AppTheme.BackgroundDark, Padding = new Padding(10) };

        _txtImportHistorySearch = new TextBox
        {
            PlaceholderText = "🔍 Search Import History by Invoice #, Supplier, Event...",
            Size = new Size(380, 32),
            Location = new Point(10, 10),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _txtImportHistorySearch.TextChanged += (s, e) => FilterImportHistory();

        var btnExportCsv = new Button
        {
            Text = "📥 Export Import History CSV",
            Size = new Size(220, 34),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(topBar.Width - 240, 8),
            Cursor = Cursors.Hand
        };
        btnExportCsv.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnExportCsv.Click += (s, e) => ExportHistoryToCsv(SupplyType.Import);

        topBar.Controls.AddRange(new Control[] { _txtImportHistorySearch, btnExportCsv });

        _gridImportHistory = CreateStyledGrid();
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "Timestamp", HeaderText = "Timestamp", FillWeight = 18 });
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "InvoiceNumber", HeaderText = "Invoice #", FillWeight = 16 });
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "PartyName", HeaderText = "Supplier Name", FillWeight = 22 });
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Event / Action", FillWeight = 18 });
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalAmount", HeaderText = "Total (Rs.)", FillWeight = 14 });
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "PaidAmount", HeaderText = "Paid (Rs.)", FillWeight = 14 });
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "RemainingAmount", HeaderText = "Balance (Rs.)", FillWeight = 14 });
        _gridImportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "HandledBy", HeaderText = "Handled By", FillWeight = 14 });

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = AppTheme.BackgroundDark };
        container.Controls.Add(_gridImportHistory);

        page.Controls.Add(container);
        page.Controls.Add(topBar);
    }

    // ── Tab 4: Exports ────────────────────────────────────────────────────────
    private void BuildExportsTab(TabPage page)
    {
        var topBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = AppTheme.BackgroundDark, Padding = new Padding(10) };

        _txtExportSearch = new TextBox
        {
            PlaceholderText = "🔍 Search Invoice #, Destination/Party...",
            Size = new Size(320, 32),
            Location = new Point(10, 10),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _txtExportSearch.TextChanged += (s, e) => FilterExports();

        var btnNewExport = new Button
        {
            Text = "＋ New Export Consignment",
            Size = new Size(230, 34),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Location = new Point(345, 8),
            Cursor = Cursors.Hand
        };
        btnNewExport.FlatAppearance.BorderSize = 0;
        btnNewExport.Click += async (s, e) => await OpenShipmentDialogAsync(null, SupplyType.Export);

        topBar.Controls.AddRange(new Control[] { _txtExportSearch, btnNewExport });

        _gridExports = CreateStyledGrid();
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Visible = false });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "InvoiceNumber", HeaderText = "Invoice / Ref #", FillWeight = 18 });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "OrderDate", HeaderText = "Date", FillWeight = 16 });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "PartyName", HeaderText = "Party / Recipient", FillWeight = 24 });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "ItemCount", HeaderText = "Items", FillWeight = 12 });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalAmount", HeaderText = "Grand Total", FillWeight = 18 });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "PaidAmount", HeaderText = "Received", FillWeight = 16 });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "RemainingAmount", HeaderText = "Balance Due", FillWeight = 16 });
        _gridExports.Columns.Add(new DataGridViewTextBoxColumn { Name = "ShipmentStatus", HeaderText = "Status", FillWeight = 16 });
        _gridExports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnPrint", HeaderText = "Print", Text = "🖨️ Delivery Note", UseColumnTextForButtonValue = true, FillWeight = 16, FlatStyle = FlatStyle.Flat });
        _gridExports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnEdit", HeaderText = "Edit", Text = "✏️ Edit", UseColumnTextForButtonValue = true, FillWeight = 12, FlatStyle = FlatStyle.Flat });
        _gridExports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnLogs", HeaderText = "Logs", Text = "📜 Logs", UseColumnTextForButtonValue = true, FillWeight = 12, FlatStyle = FlatStyle.Flat });
        _gridExports.Columns.Add(new DataGridViewButtonColumn { Name = "BtnDelete", HeaderText = "Delete", Text = "🗑️ Del", UseColumnTextForButtonValue = true, FillWeight = 12, FlatStyle = FlatStyle.Flat });

        _gridExports.CellContentClick += GridExports_CellContentClick;
        _gridExports.CellFormatting += GridExports_CellFormatting;

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = AppTheme.BackgroundDark };
        container.Controls.Add(_gridExports);

        page.Controls.Add(container);
        page.Controls.Add(topBar);
    }

    // ── Tab 5: Export History ─────────────────────────────────────────────────
    private void BuildExportHistoryTab(TabPage page)
    {
        var topBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = AppTheme.BackgroundDark, Padding = new Padding(10) };

        _txtExportHistorySearch = new TextBox
        {
            PlaceholderText = "🔍 Search Export History by Invoice #, Party, Event...",
            Size = new Size(380, 32),
            Location = new Point(10, 10),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _txtExportHistorySearch.TextChanged += (s, e) => FilterExportHistory();

        var btnExportCsv = new Button
        {
            Text = "📥 Export Export History CSV",
            Size = new Size(220, 34),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(topBar.Width - 240, 8),
            Cursor = Cursors.Hand
        };
        btnExportCsv.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnExportCsv.Click += (s, e) => ExportHistoryToCsv(SupplyType.Export);

        topBar.Controls.AddRange(new Control[] { _txtExportHistorySearch, btnExportCsv });

        _gridExportHistory = CreateStyledGrid();
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "Timestamp", HeaderText = "Timestamp", FillWeight = 18 });
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "InvoiceNumber", HeaderText = "Invoice #", FillWeight = 16 });
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "PartyName", HeaderText = "Party / Recipient", FillWeight = 22 });
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Event / Action", FillWeight = 18 });
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalAmount", HeaderText = "Total (Rs.)", FillWeight = 14 });
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "PaidAmount", HeaderText = "Received (Rs.)", FillWeight = 14 });
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "RemainingAmount", HeaderText = "Balance (Rs.)", FillWeight = 14 });
        _gridExportHistory.Columns.Add(new DataGridViewTextBoxColumn { Name = "HandledBy", HeaderText = "Handled By", FillWeight = 14 });

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = AppTheme.BackgroundDark };
        container.Controls.Add(_gridExportHistory);

        page.Controls.Add(container);
        page.Controls.Add(topBar);
    }

    private static DataGridView CreateStyledGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundDark,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 36 }
        };

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Padding = new Padding(8, 6, 8, 6),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };

        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody,
            SelectionBackColor = AppTheme.AccentHover,
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 2, 6, 2)
        };

        return grid;
    }

    public async Task RefreshAllDataAsync()
    {
        try
        {
            _allImports = await _supplyService.GetAllShipmentsAsync(SupplyType.Import);
            _allExports = await _supplyService.GetAllShipmentsAsync(SupplyType.Export);

            var allLogs = await _supplyService.GetHistoryLogsAsync();
            _importLogs = allLogs.Where(x => x.Type == SupplyType.Import).ToList();
            _exportLogs = allLogs.Where(x => x.Type == SupplyType.Export).ToList();

            decimal totalPayable = _allImports.Sum(x => x.RemainingAmount);
            decimal importTotal = _allImports.Sum(x => x.TotalAmount);
            decimal exportTotal = _allExports.Sum(x => x.TotalAmount);

            var dueAlerts = await _supplyService.GetDueAlertShipmentsAsync();

            _lblKpiTotalPayable.Text = $"Rs. {totalPayable:N2}";
            _lblKpiImports.Text = $"{_allImports.Count} Inward (Rs. {importTotal:N0})";
            _lblKpiExports.Text = $"{_allExports.Count} Outward (Rs. {exportTotal:N0})";
            _lblKpiOverdue.Text = dueAlerts.Count > 0 ? $"🚨 {dueAlerts.Count} Due/Overdue (Rs. {dueAlerts.Sum(x => x.RemainingAmount):N0})" : "✓ All Current (0 Overdue)";

            FilterImports();
            FilterImportHistory();
            FilterExports();
            FilterExportHistory();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to refresh supply data: {ex.Message}");
        }
    }

    private void FilterImports()
    {
        string q = _txtImportSearch.Text.Trim().ToLowerInvariant();
        int payFilter = _cboImportPayFilter.SelectedIndex;

        var filtered = _allImports.Where(s =>
        {
            bool matchQuery = string.IsNullOrWhiteSpace(q) ||
                s.InvoiceNumber.ToLowerInvariant().Contains(q) ||
                s.PartyName.ToLowerInvariant().Contains(q);

            bool matchPay = payFilter switch
            {
                1 => s.RemainingAmount > 0,
                2 => s.PaidAmount > 0 && s.RemainingAmount > 0,
                3 => s.RemainingAmount <= 0,
                _ => true
            };

            return matchQuery && matchPay;
        }).ToList();

        _gridImports.Rows.Clear();
        foreach (var s in filtered)
        {
            _gridImports.Rows.Add(
                s.Id,
                s.InvoiceNumber,
                s.OrderDate.ToString("dd-MMM-yyyy"),
                s.PartyName,
                s.Items.Count.ToString(),
                s.TotalAmount.ToString("N2"),
                s.PaidAmount.ToString("N2"),
                s.RemainingAmount.ToString("N2"),
                s.PaymentStatus.ToString(),
                s.ShipmentStatus.ToString()
            );
        }
    }

    private void FilterImportHistory()
    {
        string q = _txtImportHistorySearch.Text.Trim().ToLowerInvariant();

        var filtered = _importLogs.Where(s =>
            string.IsNullOrWhiteSpace(q) ||
            s.InvoiceNumber.ToLowerInvariant().Contains(q) ||
            s.PartyName.ToLowerInvariant().Contains(q) ||
            s.Status.ToLowerInvariant().Contains(q)
        ).ToList();

        _gridImportHistory.Rows.Clear();
        foreach (var log in filtered.Take(300))
        {
            _gridImportHistory.Rows.Add(
                log.LoggedAt.ToString("dd-MMM-yyyy hh:mm tt"),
                log.InvoiceNumber,
                log.PartyName,
                log.Status,
                log.TotalAmount.ToString("N2"),
                log.PaidAmount.ToString("N2"),
                log.RemainingAmount.ToString("N2"),
                string.IsNullOrWhiteSpace(log.HandledBy) ? "System" : log.HandledBy
            );
        }
    }

    private void FilterExports()
    {
        string q = _txtExportSearch.Text.Trim().ToLowerInvariant();

        var filtered = _allExports.Where(s =>
            string.IsNullOrWhiteSpace(q) ||
            s.InvoiceNumber.ToLowerInvariant().Contains(q) ||
            s.PartyName.ToLowerInvariant().Contains(q)
        ).ToList();

        _gridExports.Rows.Clear();
        foreach (var s in filtered)
        {
            _gridExports.Rows.Add(
                s.Id,
                s.InvoiceNumber,
                s.OrderDate.ToString("dd-MMM-yyyy"),
                s.PartyName,
                s.Items.Count.ToString(),
                s.TotalAmount.ToString("N2"),
                s.PaidAmount.ToString("N2"),
                s.RemainingAmount.ToString("N2"),
                s.ShipmentStatus.ToString()
            );
        }
    }

    private void FilterExportHistory()
    {
        string q = _txtExportHistorySearch.Text.Trim().ToLowerInvariant();

        var filtered = _exportLogs.Where(s =>
            string.IsNullOrWhiteSpace(q) ||
            s.InvoiceNumber.ToLowerInvariant().Contains(q) ||
            s.PartyName.ToLowerInvariant().Contains(q) ||
            s.Status.ToLowerInvariant().Contains(q)
        ).ToList();

        _gridExportHistory.Rows.Clear();
        foreach (var log in filtered.Take(300))
        {
            _gridExportHistory.Rows.Add(
                log.LoggedAt.ToString("dd-MMM-yyyy hh:mm tt"),
                log.InvoiceNumber,
                log.PartyName,
                log.Status,
                log.TotalAmount.ToString("N2"),
                log.PaidAmount.ToString("N2"),
                log.RemainingAmount.ToString("N2"),
                string.IsNullOrWhiteSpace(log.HandledBy) ? "System" : log.HandledBy
            );
        }
    }

    // ── Grid Actions & Formats ────────────────────────────────────────────────

    private async void GridImports_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridImports.Rows.Count) return;
        int id = Convert.ToInt32(_gridImports.Rows[e.RowIndex].Cells["Id"].Value);
        var shipment = _allImports.FirstOrDefault(x => x.Id == id);
        if (shipment == null) return;

        if (e.ColumnIndex == _gridImports.Columns["BtnPrint"].Index)
        {
            var printer = new SupplyReceiptPrinter(shipment);
            printer.Print(preview: true);
        }
        else if (e.ColumnIndex == _gridImports.Columns["BtnEdit"].Index)
        {
            await OpenShipmentDialogAsync(shipment.Id, SupplyType.Import);
        }
        else if (e.ColumnIndex == _gridImports.Columns["BtnPay"].Index)
        {
            using var payDlg = new SupplyPaymentLogDialog(shipment);
            if (payDlg.ShowDialog(this) == DialogResult.OK)
            {
                await _supplyService.RecordPaymentAsync(shipment.Id, payDlg.AmountPaid, payDlg.HandledBy, payDlg.Notes);
                UIHelper.ShowSuccess("Payment logged successfully!");
                await RefreshAllDataAsync();
            }
        }
        else if (e.ColumnIndex == _gridImports.Columns["BtnLogs"].Index)
        {
            using var logsDlg = new SupplyShipmentLogsDialog(shipment.Id, shipment.InvoiceNumber, _serviceProvider);
            logsDlg.ShowDialog(this);
        }
        else if (e.ColumnIndex == _gridImports.Columns["BtnDelete"].Index)
        {
            if (UIHelper.Confirm($"Are you sure you want to delete / cancel Import '{shipment.InvoiceNumber}'? Inventory increments will be reversed.", "Confirm Delete"))
            {
                await _supplyService.DeleteShipmentAsync(shipment.Id);
                UIHelper.ShowSuccess("Consignment deleted and inventory reversed.");
                await RefreshAllDataAsync();
            }
        }
    }

    private void GridImports_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridImports.Rows.Count) return;

        if (e.ColumnIndex == _gridImports.Columns["PaymentStatus"].Index)
        {
            string status = e.Value?.ToString() ?? "";
            if (status == "Paid") e.CellStyle!.ForeColor = AppTheme.AccentSuccess;
            else if (status == "Partial") e.CellStyle!.ForeColor = AppTheme.AccentWarning;
            else e.CellStyle!.ForeColor = AppTheme.AccentDanger;
            e.CellStyle!.Font = new Font(AppTheme.FontBody, FontStyle.Bold);
        }
        else if (e.ColumnIndex == _gridImports.Columns["RemainingAmount"].Index)
        {
            if (decimal.TryParse(e.Value?.ToString(), out decimal bal) && bal > 0)
            {
                e.CellStyle!.ForeColor = AppTheme.AccentDanger;
                e.CellStyle.Font = new Font(AppTheme.FontBody, FontStyle.Bold);
            }
        }
    }

    private async void GridExports_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridExports.Rows.Count) return;
        int id = Convert.ToInt32(_gridExports.Rows[e.RowIndex].Cells["Id"].Value);
        var shipment = _allExports.FirstOrDefault(x => x.Id == id);
        if (shipment == null) return;

        if (e.ColumnIndex == _gridExports.Columns["BtnPrint"].Index)
        {
            var printer = new SupplyReceiptPrinter(shipment);
            printer.Print(preview: true);
        }
        else if (e.ColumnIndex == _gridExports.Columns["BtnEdit"].Index)
        {
            await OpenShipmentDialogAsync(shipment.Id, SupplyType.Export);
        }
        else if (e.ColumnIndex == _gridExports.Columns["BtnLogs"].Index)
        {
            using var logsDlg = new SupplyShipmentLogsDialog(shipment.Id, shipment.InvoiceNumber, _serviceProvider);
            logsDlg.ShowDialog(this);
        }
        else if (e.ColumnIndex == _gridExports.Columns["BtnDelete"].Index)
        {
            if (UIHelper.Confirm($"Are you sure you want to delete Outward Export '{shipment.InvoiceNumber}'? Stock decrements will be reversed.", "Confirm Delete"))
            {
                await _supplyService.DeleteShipmentAsync(shipment.Id);
                UIHelper.ShowSuccess("Consignment deleted and stock restored.");
                await RefreshAllDataAsync();
            }
        }
    }

    private void GridExports_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridExports.Rows.Count) return;
        if (e.ColumnIndex == _gridExports.Columns["ShipmentStatus"].Index)
        {
            e.CellStyle!.Font = new Font(AppTheme.FontBody, FontStyle.Bold);
            e.CellStyle.ForeColor = AppTheme.AccentPrimary;
        }
    }

    private async Task OpenShipmentDialogAsync(int? id, SupplyType type)
    {
        using var dlg = new SupplyShipmentEditDialog(_serviceProvider, id, type);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            await RefreshAllDataAsync();
        }
    }



    private async void BtnAiScan_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Select Supplier Invoice / Bill Image for AI Scan",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.pdf)|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.pdf|All Files (*.*)|*.*"
        };

        if (ofd.ShowDialog() != DialogResult.OK) return;

        try
        {
            Cursor = Cursors.WaitCursor;
            var ocrResult = await _ocrEngine.ScanBillAsync(ofd.FileName);
            Cursor = Cursors.Default;

            using var reviewDlg = new BillImportReviewDialog(ofd.FileName, ocrResult, _serviceProvider);
            if (reviewDlg.ShowDialog(this) == DialogResult.OK && reviewDlg.ResultShipment != null)
            {
                using var editDlg = new SupplyShipmentEditDialog(_serviceProvider, null, SupplyType.Import);
                editDlg.LoadFromOcrResult(reviewDlg.ResultShipment);
                if (editDlg.ShowDialog(this) == DialogResult.OK)
                {
                    await RefreshAllDataAsync();
                }
            }
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            UIHelper.ShowError($"AI OCR scanner error: {ex.Message}");
        }
    }

    private void ExportHistoryToCsv(SupplyType type)
    {
        try
        {
            var logsToExport = type == SupplyType.Import ? _importLogs : _exportLogs;
            string prefix = type == SupplyType.Import ? "Import" : "Export";

            using var sfd = new SaveFileDialog
            {
                Title = $"Save {prefix} History as CSV",
                Filter = "CSV Files (*.csv)|*.csv",
                FileName = $"{prefix}_Consignment_History_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                using var sw = new StreamWriter(sfd.FileName);
                sw.WriteLine("Timestamp,InvoiceNumber,PartyName,Status,TotalAmount,PaidAmount,RemainingAmount,HandledBy");
                foreach (var log in logsToExport)
                {
                    sw.WriteLine($"\"{log.LoggedAt:yyyy-MM-dd HH:mm:ss}\",\"{log.InvoiceNumber}\",\"{log.PartyName.Replace("\"", "\"\"")}\",\"{log.Status}\",\"{log.TotalAmount}\",\"{log.PaidAmount}\",\"{log.RemainingAmount}\",\"{log.HandledBy}\"");
                }
                UIHelper.ShowSuccess($"{prefix} history exported to CSV successfully!");
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to export CSV: {ex.Message}");
        }
    }
}
