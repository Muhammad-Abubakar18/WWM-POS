using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Forms.Sales;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Customers;

public sealed class CustomerLedgerForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ICustomerService _customerService;
    private readonly ISaleService _saleService;
    private readonly int? _initialCustomerId;

    private ComboBox _cmbCustomer = null!;
    private List<CustomerDto> _allCustomers = new();
    private CustomerDto? _selectedCustomer;
    private CustomerLedgerDto? _currentLedger;

    private Label _lblCustName = null!;
    private Label _lblCustPhone = null!;
    private Label _lblCurrentBalance = null!;
    private Label _lblBalanceStatus = null!;
    private Label _lblTotalPurchases = null!;
    private Label _lblTotalPurchasesSub = null!;
    private Label _lblTotalPaid = null!;
    private Label _lblTotalPaidSub = null!;

    private ComboBox _cmbPeriod = null!;
    private DateTimePicker _dtFrom = null!;
    private DateTimePicker _dtTo = null!;
    private Button _btnRefresh = null!;
    private Button _btnWhatsApp = null!;
    private Button _btnExport = null!;
    private Button _btnAllReceivables = null!;
    private CheckBox _chkCreditOnly = null!;

    private DataGridView _grid = null!;
    private bool _isUpdatingDates = false;

    public CustomerLedgerForm(IServiceProvider serviceProvider, int? initialCustomerId = null)
    {
        _serviceProvider = serviceProvider;
        _customerService = serviceProvider.GetRequiredService<ICustomerService>();
        _saleService = serviceProvider.GetRequiredService<ISaleService>();
        _initialCustomerId = initialCustomerId;

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "Walk & Wear Mall — Customer Ledger & Statement of Account";
        Size = new Size(1180, 760);
        MinimumSize = new Size(1000, 620);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));  // 0: Header
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));  // 1: Search & Selector Bar
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));  // 2: Profile & KPI Cards
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 3: Filter & Action Toolbar
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // 4: DataGrid Table

        // ── 0. Header Panel ──
        var pnlHeader = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "📒 Customer Ledger & Statement of Account (کھاتہ)",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Top,
            AutoSize = true
        };
        var lblSub = new Label
        {
            Text = "Search customer by name or phone to view live transaction history, invoices, payments, and running balance.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Bottom,
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSub);

        // ── 1. Search & Customer Selector ──
        var pnlSearch = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlSearch.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlSearch.Width - 1, pnlSearch.Height - 1);
        };

        var searchLayout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        var lblSelect = new Label
        {
            Text = "🔍 Search & Select Customer:",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 8, 8, 0)
        };

        _cmbCustomer = new ComboBox
        {
            Width = 420,
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems,
            Font = new Font("Segoe UI", 10f),
            Margin = new Padding(0, 4, 12, 0)
        };
        _cmbCustomer.SelectedIndexChanged += async (s, e) => await OnCustomerSelectionChangedAsync();

        searchLayout.Controls.Add(lblSelect);
        searchLayout.Controls.Add(_cmbCustomer);
        pnlSearch.Controls.Add(searchLayout);

        // ── 2. Profile & KPI Cards Panel ──
        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        };
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F)); // Customer Info
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F)); // Outstanding Balance
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22.5F)); // Purchases
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22.5F)); // Paid

        // Card 1: Customer Info
        var cardCustomer = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 0, 4, 0) };
        cardCustomer.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardCustomer.Width - 1, cardCustomer.Height - 1); };
        _lblCustName = new Label { Text = "No Customer Selected", Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), ForeColor = AppTheme.TextPrimary, AutoSize = true, Location = new Point(10, 8) };
        _lblCustPhone = new Label { Text = "Select a customer to view ledger", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 36) };
        cardCustomer.Controls.Add(_lblCustName);
        cardCustomer.Controls.Add(_lblCustPhone);

        // Card 2: Current Outstanding Balance
        var cardBalance = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(2, 0, 2, 0) };
        cardBalance.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardBalance.Width - 1, cardBalance.Height - 1); };
        var lblBalTitle = new Label { Text = "CURRENT BALANCE DUE", Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = Color.FromArgb(234, 88, 12), AutoSize = true, Location = new Point(10, 8) };
        _lblCurrentBalance = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 13.5f, FontStyle.Bold), ForeColor = Color.FromArgb(234, 88, 12), AutoSize = true, Location = new Point(10, 28) };
        _lblBalanceStatus = new Label { Text = "Account Cleared", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 58) };
        cardBalance.Controls.Add(lblBalTitle);
        cardBalance.Controls.Add(_lblCurrentBalance);
        cardBalance.Controls.Add(_lblBalanceStatus);

        // Card 3: Total Purchases
        var cardPurchases = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(2, 0, 2, 0) };
        cardPurchases.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardPurchases.Width - 1, cardPurchases.Height - 1); };
        var lblPurchTitle = new Label { Text = "TOTAL PURCHASES (DR)", Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = AppTheme.AccentPrimary, AutoSize = true, Location = new Point(10, 8) };
        _lblTotalPurchases = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 13.5f, FontStyle.Bold), ForeColor = AppTheme.AccentPrimary, AutoSize = true, Location = new Point(10, 28) };
        _lblTotalPurchasesSub = new Label { Text = "0 Invoices", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 58) };
        cardPurchases.Controls.Add(lblPurchTitle);
        cardPurchases.Controls.Add(_lblTotalPurchases);
        cardPurchases.Controls.Add(_lblTotalPurchasesSub);

        // Card 4: Total Received
        var cardPaid = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(4, 0, 0, 0) };
        cardPaid.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardPaid.Width - 1, cardPaid.Height - 1); };
        var lblPaidTitle = new Label { Text = "TOTAL RECEIVED (CR)", Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, AutoSize = true, Location = new Point(10, 8) };
        _lblTotalPaid = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 13.5f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, AutoSize = true, Location = new Point(10, 28) };
        _lblTotalPaidSub = new Label { Text = "0 Payments", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 58) };
        cardPaid.Controls.Add(lblPaidTitle);
        cardPaid.Controls.Add(_lblTotalPaid);
        cardPaid.Controls.Add(_lblTotalPaidSub);

        kpiPanel.Controls.Add(cardCustomer, 0, 0);
        kpiPanel.Controls.Add(cardBalance, 1, 0);
        kpiPanel.Controls.Add(cardPurchases, 2, 0);
        kpiPanel.Controls.Add(cardPaid, 3, 0);

        // ── 3. Filter & Action Toolbar ──
        var filterPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(8, 6, 8, 6),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            Margin = new Padding(0, 0, 0, 6)
        };
        filterPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, filterPanel.Width - 1, filterPanel.Height - 1);
        };

        _cmbPeriod = new ComboBox
        {
            Width = 130,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Margin = new Padding(0, 4, 8, 0)
        };
        _cmbPeriod.Items.AddRange(new string[] { "All Time", "Today", "Yesterday", "Last 30 Days", "This Month", "Last Month", "This Year" });
        _cmbPeriod.SelectedIndex = 0;

        var lblFrom = new Label { Text = "From:", AutoSize = true, Margin = new Padding(0, 9, 2, 0), ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _dtFrom = new DateTimePicker { Width = 95, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddMonths(-1), Font = AppTheme.FontBody, Margin = new Padding(0, 5, 8, 0), Enabled = false };

        var lblTo = new Label { Text = "To:", AutoSize = true, Margin = new Padding(0, 9, 2, 0), ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _dtTo = new DateTimePicker { Width = 95, Format = DateTimePickerFormat.Short, Value = DateTime.Today, Font = AppTheme.FontBody, Margin = new Padding(0, 5, 12, 0), Enabled = false };

        _cmbPeriod.SelectedIndexChanged += async (s, e) =>
        {
            if (_isUpdatingDates) return;
            _isUpdatingDates = true;
            var now = DateTime.Today;
            string sel = _cmbPeriod.SelectedItem?.ToString() ?? "All Time";

            if (sel == "All Time")
            {
                _dtFrom.Enabled = false;
                _dtTo.Enabled = false;
            }
            else
            {
                _dtFrom.Enabled = true;
                _dtTo.Enabled = true;
                switch (sel)
                {
                    case "Today":
                        _dtFrom.Value = now; _dtTo.Value = now; break;
                    case "Yesterday":
                        _dtFrom.Value = now.AddDays(-1); _dtTo.Value = now.AddDays(-1); break;
                    case "Last 30 Days":
                        _dtFrom.Value = now.AddDays(-30); _dtTo.Value = now; break;
                    case "This Month":
                        _dtFrom.Value = new DateTime(now.Year, now.Month, 1);
                        _dtTo.Value = new DateTime(now.Year, now.Month, DateTime.DaysInMonth(now.Year, now.Month));
                        break;
                    case "Last Month":
                        var prev = now.AddMonths(-1);
                        _dtFrom.Value = new DateTime(prev.Year, prev.Month, 1);
                        _dtTo.Value = new DateTime(prev.Year, prev.Month, DateTime.DaysInMonth(prev.Year, prev.Month));
                        break;
                    case "This Year":
                        _dtFrom.Value = new DateTime(now.Year, 1, 1);
                        _dtTo.Value = new DateTime(now.Year, 12, 31);
                        break;
                }
            }
            _isUpdatingDates = false;
            await LoadLedgerDataAsync();
        };

        _dtFrom.ValueChanged += async (s, e) => { if (!_isUpdatingDates && _cmbPeriod.SelectedItem?.ToString() != "All Time") await LoadLedgerDataAsync(); };
        _dtTo.ValueChanged += async (s, e) => { if (!_isUpdatingDates && _cmbPeriod.SelectedItem?.ToString() != "All Time") await LoadLedgerDataAsync(); };

        _chkCreditOnly = new CheckBox
        {
            Text = "Credit / Due Only",
            AutoSize = true,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 8, 10, 0),
            Cursor = Cursors.Hand
        };
        _chkCreditOnly.CheckedChanged += (_, _) => PopulateLedgerGrid();

        _btnRefresh = new Button { Text = "🔄 Refresh", Height = 34, Width = 95, Margin = new Padding(0, 2, 8, 0), Cursor = Cursors.Hand };
        AppTheme.StyleSecondaryButton(_btnRefresh);
        _btnRefresh.Click += async (s, e) => await LoadLedgerDataAsync();

        _btnAllReceivables = new Button { Text = "📋 All Credit Dues", Height = 34, Width = 140, Margin = new Padding(0, 2, 8, 0), Cursor = Cursors.Hand };
        AppTheme.StyleSecondaryButton(_btnAllReceivables);
        _btnAllReceivables.Click += async (s, e) => await OpenAllCreditReceivablesAsync();

        _btnWhatsApp = new Button { Text = "💬 WhatsApp", Height = 34, Width = 115, Margin = new Padding(0, 2, 8, 0), Cursor = Cursors.Hand };
        AppTheme.StyleCustomColorButton(_btnWhatsApp, Color.FromArgb(37, 211, 102));
        _btnWhatsApp.Click += (s, e) => SendWhatsAppStatement();

        _btnExport = new Button { Text = "📥 Download Statement", Height = 34, Width = 180, Margin = new Padding(0, 2, 0, 0), Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        AppTheme.StylePrimaryButton(_btnExport);
        _btnExport.Click += (s, e) => OpenExportDialog();

        filterPanel.Controls.Add(_cmbPeriod);
        filterPanel.Controls.Add(lblFrom);
        filterPanel.Controls.Add(_dtFrom);
        filterPanel.Controls.Add(lblTo);
        filterPanel.Controls.Add(_dtTo);
        filterPanel.Controls.Add(_chkCreditOnly);
        filterPanel.Controls.Add(_btnRefresh);
        filterPanel.Controls.Add(_btnAllReceivables);
        filterPanel.Controls.Add(_btnWhatsApp);
        filterPanel.Controls.Add(_btnExport);

        // ── 4. Ledger DataGridView ──
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            AutoGenerateColumns = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 42 },
            ColumnHeadersHeight = 38,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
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
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Padding = new Padding(6, 0, 6, 0)
            }
        };

        var colDate = new DataGridViewTextBoxColumn { Name = "ColDate", HeaderText = "Date & Time", FillWeight = 110, MinimumWidth = 100 };
        var colType = new DataGridViewTextBoxColumn { Name = "ColType", HeaderText = "Type", FillWeight = 75, MinimumWidth = 65 };
        var colRef = new DataGridViewTextBoxColumn { Name = "ColRef", HeaderText = "Reference #", FillWeight = 110, MinimumWidth = 95 };
        var colDesc = new DataGridViewTextBoxColumn { Name = "ColDesc", HeaderText = "Particulars / Description", FillWeight = 220, MinimumWidth = 160 };
        
        var colDebit = new DataGridViewTextBoxColumn
        {
            Name = "ColDebit",
            HeaderText = "Debit (Bill PKR)",
            FillWeight = 95,
            MinimumWidth = 85,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
        };

        var colCredit = new DataGridViewTextBoxColumn
        {
            Name = "ColCredit",
            HeaderText = "Credit (Paid PKR)",
            FillWeight = 95,
            MinimumWidth = 85,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
        };

        var colBal = new DataGridViewTextBoxColumn
        {
            Name = "ColBal",
            HeaderText = "Running Balance",
            FillWeight = 110,
            MinimumWidth = 95,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        };

        var colAction = new DataGridViewButtonColumn
        {
            Name = "ColAction",
            HeaderText = "Action",
            Text = "👁 Details",
            UseColumnTextForButtonValue = true,
            FillWeight = 75,
            MinimumWidth = 65,
            FlatStyle = FlatStyle.Flat
        };
        colAction.DefaultCellStyle.ForeColor = AppTheme.AccentPrimary;
        colAction.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        _grid.Columns.AddRange(colDate, colType, colRef, colDesc, colDebit, colCredit, colBal, colAction);
        _grid.CellContentClick += Grid_CellContentClick;
        _grid.CellDoubleClick += Grid_CellDoubleClick;

        root.Controls.Add(pnlHeader, 0, 0);
        root.Controls.Add(pnlSearch, 0, 1);
        root.Controls.Add(kpiPanel, 0, 2);
        root.Controls.Add(filterPanel, 0, 3);
        root.Controls.Add(_grid, 0, 4);

        Controls.Add(root);

        Load += async (s, e) => await InitializeDataAsync();
    }

    private async Task InitializeDataAsync()
    {
        try
        {
            var customers = (await _customerService.GetAllAsync(includeInactive: true)).OrderBy(c => c.Name).ToList();
            _allCustomers = customers;

            _cmbCustomer.DisplayMember = "DisplayText";
            _cmbCustomer.ValueMember = "Id";

            var items = customers.Select(c => new CustomerComboItem(c)).ToList();
            _cmbCustomer.DataSource = items;

            if (_initialCustomerId.HasValue)
            {
                _cmbCustomer.SelectedValue = _initialCustomerId.Value;
            }
            else if (items.Any())
            {
                _cmbCustomer.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load customer list: {ex.Message}");
        }
    }

    private sealed class CustomerComboItem
    {
        public CustomerDto Customer { get; }
        public int Id => Customer.Id;
        public string DisplayText => string.IsNullOrWhiteSpace(Customer.Phone)
            ? Customer.Name
            : $"{Customer.Name} ({Customer.Phone})";

        public CustomerComboItem(CustomerDto c) { Customer = c; }
        public override string ToString() => DisplayText;
    }

    private async Task OnCustomerSelectionChangedAsync()
    {
        if (_cmbCustomer.SelectedItem is CustomerComboItem item)
        {
            _selectedCustomer = item.Customer;
            await LoadLedgerDataAsync();
        }
    }

    private async Task LoadLedgerDataAsync()
    {
        if (_selectedCustomer == null)
        {
            ClearLedgerView();
            return;
        }

        try
        {
            DateTime? from = _cmbPeriod.SelectedItem?.ToString() == "All Time" ? null : _dtFrom.Value.Date;
            DateTime? to = _cmbPeriod.SelectedItem?.ToString() == "All Time" ? null : _dtTo.Value.Date;

            _currentLedger = await _customerService.GetCustomerLedgerAsync(_selectedCustomer.Id, from, to);

            if (_currentLedger == null)
            {
                ClearLedgerView();
                return;
            }

            // Update Profile & KPI Card
            _lblCustName.Text = $"👤 {_currentLedger.CustomerName}";
            string phoneStr = string.IsNullOrWhiteSpace(_currentLedger.CustomerPhone) ? "No phone" : $"📞 {_currentLedger.CustomerPhone}";
            string addrStr = string.IsNullOrWhiteSpace(_currentLedger.CustomerAddress) ? "" : $" • 📍 {_currentLedger.CustomerAddress}";
            _lblCustPhone.Text = $"{phoneStr}{addrStr}";

            _lblCurrentBalance.Text = _currentLedger.Summary.FormattedCurrentBalance;
            if (_currentLedger.Summary.HasOutstanding)
            {
                _lblCurrentBalance.ForeColor = Color.FromArgb(234, 88, 12);
                _lblBalanceStatus.Text = "⚠️ Outstanding Balance Due";
                _lblBalanceStatus.ForeColor = Color.FromArgb(234, 88, 12);
            }
            else
            {
                _lblCurrentBalance.ForeColor = AppTheme.AccentSuccess;
                _lblBalanceStatus.Text = "✓ Account Fully Cleared";
                _lblBalanceStatus.ForeColor = AppTheme.AccentSuccess;
            }

            _lblTotalPurchases.Text = _currentLedger.Summary.FormattedTotalDebit;
            _lblTotalPurchasesSub.Text = $"{_currentLedger.Summary.TotalInvoicesCount} Total Invoices";

            _lblTotalPaid.Text = _currentLedger.Summary.FormattedTotalCredit;
            _lblTotalPaidSub.Text = $"{_currentLedger.Summary.TotalPaymentsCount} Total Payments";

            PopulateLedgerGrid();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load customer ledger: {ex.Message}");
        }
    }

    private void PopulateLedgerGrid()
    {
        if (_currentLedger == null) return;

        _grid.Rows.Clear();

        if (_currentLedger.OpeningBalance != 0)
        {
            int opIdx = _grid.Rows.Add(
                "—",
                "OP-BAL",
                "—",
                "Opening Balance Brought Forward",
                _currentLedger.OpeningBalance > 0 ? UIHelper.FormatCurrency(_currentLedger.OpeningBalance) : "—",
                _currentLedger.OpeningBalance < 0 ? UIHelper.FormatCurrency(Math.Abs(_currentLedger.OpeningBalance)) : "—",
                UIHelper.FormatCurrency(_currentLedger.OpeningBalance),
                ""
            );
            _grid.Rows[opIdx].DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Italic);
            _grid.Rows[opIdx].DefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        }

        bool creditOnly = _chkCreditOnly?.Checked == true;
        var entries = creditOnly
            ? _currentLedger.Entries.Where(e =>
                e.EntryType == LedgerEntryType.Payment ||
                e.PaymentMethod == PaymentMethod.PayLater ||
                e.SaleStatus == SaleStatus.Pending).ToList()
            : _currentLedger.Entries;

        foreach (var e in entries)
        {
            string typeText = e.EntryType switch
            {
                LedgerEntryType.Invoice => "🧾 Invoice",
                LedgerEntryType.Payment => "💰 Payment",
                LedgerEntryType.ReturnOrRefund => "🔄 Return",
                _ => "Adj"
            };

            string desc = e.Description;
            if (e.Items != null && e.Items.Count > 0)
            {
                var itemPreview = string.Join(", ", e.Items.Take(2).Select(i => $"{i.ProductName} ×{i.Quantity}"));
                if (e.Items.Count > 2) itemPreview += $" (+{e.Items.Count - 2} more)";
                desc = $"{e.Description} [{itemPreview}]";
            }

            string debitText = e.Debit > 0 ? UIHelper.FormatCurrency(e.Debit) : "—";
            string creditText = e.Credit > 0 ? UIHelper.FormatCurrency(e.Credit) : "—";
            string balText = UIHelper.FormatCurrency(e.RunningBalance);

            int rowIdx = _grid.Rows.Add(
                e.Date.ToString("yyyy-MM-dd HH:mm"),
                typeText,
                e.Reference,
                desc,
                debitText,
                creditText,
                balText,
                e.SaleId.HasValue ? "👁 Details" : ""
            );

            var row = _grid.Rows[rowIdx];
            row.Tag = e;

            if (e.EntryType == LedgerEntryType.Payment)
            {
                row.Cells["ColCredit"].Style.ForeColor = AppTheme.AccentSuccess;
                row.Cells["ColCredit"].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            }
            else if (e.EntryType == LedgerEntryType.Invoice)
            {
                row.Cells["ColDebit"].Style.ForeColor = AppTheme.TextPrimary;
            }

            if (e.RunningBalance > 0)
            {
                row.Cells["ColBal"].Style.ForeColor = Color.FromArgb(234, 88, 12);
            }
            else
            {
                row.Cells["ColBal"].Style.ForeColor = AppTheme.AccentSuccess;
            }
        }
    }

    private async Task OpenAllCreditReceivablesAsync()
    {
        try
        {
            var receivables = await _customerService.GetCreditReceivablesSummaryAsync();

            if (receivables.Count == 0)
            {
                UIHelper.ShowInfo("Great news! There are currently no outstanding credit receivables.", "All Credit Dues");
                return;
            }

            using var dlg = new Form
            {
                Text = "Walk & Wear Mall — All Outstanding Credit Receivables",
                Size = new Size(880, 540),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = AppTheme.BackgroundDark,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody
            };

            decimal totalReceivable = receivables.Sum(c => c.OutstandingDue);
            var lblSummary = new Label
            {
                Text = $"Total Outstanding Credit Across {receivables.Count} Customers: {UIHelper.FormatCurrency(totalReceivable)}   (Double-click a row to open their ledger)",
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(14, 12, 14, 6),
                Font = AppTheme.FontBodyBold,
                ForeColor = AppTheme.AccentDanger
            };

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };
            AppTheme.StyleDataGridView(grid);
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Customer Name", FillWeight = 24 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Phone", HeaderText = "Phone", FillWeight = 16 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Bills", HeaderText = "Pending Bills", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Total Billed", FillWeight = 16, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Paid", HeaderText = "Total Paid", FillWeight = 16, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Due", HeaderText = "Credit Due", FillWeight = 16, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });

            foreach (var r in receivables)
            {
                int idx = grid.Rows.Add(
                    r.CustomerName,
                    string.IsNullOrWhiteSpace(r.Phone) ? "—" : r.Phone,
                    r.PendingInvoicesCount.ToString(),
                    UIHelper.FormatCurrency(r.TotalCreditGiven),
                    UIHelper.FormatCurrency(r.TotalPaid),
                    UIHelper.FormatCurrency(r.OutstandingDue));
                grid.Rows[idx].Tag = r.CustomerId;
                grid.Rows[idx].Cells["Due"].Style.ForeColor = AppTheme.AccentDanger;
                grid.Rows[idx].Cells["Due"].Style.Font = AppTheme.FontBodyBold;
            }

            grid.CellDoubleClick += async (_, args) =>
            {
                if (args.RowIndex >= 0 && grid.Rows[args.RowIndex].Tag is int custId)
                {
                    dlg.Close();
                    foreach (var item in _cmbCustomer.Items)
                    {
                        if (item is CustomerComboItem ci && ci.Customer.Id == custId)
                        {
                            _cmbCustomer.SelectedItem = item;
                            break;
                        }
                    }
                    await LoadLedgerDataAsync();
                }
            };

            dlg.Controls.Add(grid);
            dlg.Controls.Add(lblSummary);
            dlg.ShowDialog(this);
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load credit receivables: {ex.Message}");
        }
    }

    private void ClearLedgerView()
    {
        _lblCustName.Text = "No Customer Selected";
        _lblCustPhone.Text = "Select a customer from the dropdown above";
        _lblCurrentBalance.Text = "PKR 0";
        _lblBalanceStatus.Text = "Account Cleared";
        _lblTotalPurchases.Text = "PKR 0";
        _lblTotalPurchasesSub.Text = "0 Invoices";
        _lblTotalPaid.Text = "PKR 0";
        _lblTotalPaidSub.Text = "0 Payments";
        _grid.Rows.Clear();
    }

    private async void Grid_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["ColAction"].Index)
        {
            await OpenSelectedSaleDetailsAsync(e.RowIndex);
        }
    }

    private async void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0)
        {
            await OpenSelectedSaleDetailsAsync(e.RowIndex);
        }
    }

    private async Task OpenSelectedSaleDetailsAsync(int rowIndex)
    {
        var row = _grid.Rows[rowIndex];
        if (row.Tag is CustomerLedgerEntryDto entry && entry.SaleId.HasValue)
        {
            var sale = await _saleService.GetByIdAsync(entry.SaleId.Value);
            if (sale != null)
            {
                using var detailsForm = new SaleDetailsForm(sale, _serviceProvider);
                if (detailsForm.ShowDialog(this) == DialogResult.OK)
                {
                    await LoadLedgerDataAsync();
                }
            }
        }
    }

    private void SendWhatsAppStatement()
    {
        if (_currentLedger == null || string.IsNullOrWhiteSpace(_currentLedger.CustomerPhone))
        {
            UIHelper.ShowWarning("This customer does not have a valid phone number recorded.");
            return;
        }

        string msg = $"Dear {_currentLedger.CustomerName},\n\n" +
                     $"Here is your Account Statement Summary:\n" +
                     $"• Total Purchases: {_currentLedger.Summary.FormattedTotalDebit}\n" +
                     $"• Total Paid: {_currentLedger.Summary.FormattedTotalCredit}\n" +
                     $"• Current Outstanding Balance: {_currentLedger.Summary.FormattedCurrentBalance}\n\n" +
                     $"Thank you for your business!";

        WhatsAppHelper.OpenChat(_currentLedger.CustomerPhone, msg);
    }

    private void OpenExportDialog()
    {
        if (_currentLedger == null)
        {
            UIHelper.ShowWarning("Please select a customer first to export their ledger statement.");
            return;
        }

        using var exportDlg = new CustomerLedgerExportDialog(_currentLedger, _serviceProvider);
        exportDlg.ShowDialog(this);
    }
}
