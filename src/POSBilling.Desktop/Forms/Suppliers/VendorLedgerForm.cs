using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class VendorLedgerForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISupplierService _supplierService;
    private readonly int? _initialSupplierId;

    private ComboBox _cmbSupplier = null!;
    private List<SupplierDto> _allSuppliers = new();
    private SupplierDto? _selectedSupplier;
    private VendorLedgerDto? _currentLedger;

    private Label _lblVendorName = null!;
    private Label _lblVendorInfo = null!;
    private Label _lblCurrentPayable = null!;
    private Label _lblPayableStatus = null!;
    private Label _lblTotalBills = null!;
    private Label _lblTotalBillsSub = null!;
    private Label _lblTotalPaid = null!;
    private Label _lblTotalPaidSub = null!;

    private ComboBox _cmbPeriod = null!;
    private DateTimePicker _dtFrom = null!;
    private DateTimePicker _dtTo = null!;
    private Button _btnRefresh = null!;
    private Button _btnPayVendor = null!;
    private Button _btnExport = null!;

    private DataGridView _grid = null!;
    private bool _isUpdatingDates = false;

    public VendorLedgerForm(IServiceProvider serviceProvider, int? initialSupplierId = null)
    {
        _serviceProvider = serviceProvider;
        _supplierService = serviceProvider.GetRequiredService<ISupplierService>();
        _initialSupplierId = initialSupplierId;

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "HS fitness & sports — Vendor Ledger & Accounts Payable Statement";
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));  // 1: Vendor Selector
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));  // 2: KPI Cards
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 3: Filter & Actions
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // 4: Ledger Grid

        // ── 0. Header ────────────────────────────────────────────────────────
        var pnlHeader = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "📒 Vendor Ledger & Accounts Payable Statement",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Top,
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Unified chronological statement of vendor bills, import consignments, outsource costs, payments, and running balance.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblSubtitle);
        pnlHeader.Controls.Add(lblTitle);

        // ── 1. Vendor Selector Bar ───────────────────────────────────────────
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

        var lblSel = new Label
        {
            Text = "Select Vendor / Supplier:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(12, 14)
        };

        _cmbSupplier = new ComboBox
        {
            Width = 420,
            Location = new Point(195, 10),
            Font = AppTheme.FontInput,
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems
        };
        _cmbSupplier.SelectedIndexChanged += async (s, e) =>
        {
            if (_cmbSupplier.SelectedItem is SupplierComboItem item)
            {
                _selectedSupplier = item.Supplier;
                await LoadLedgerDataAsync();
            }
        };

        pnlSearch.Controls.Add(lblSel);
        pnlSearch.Controls.Add(_cmbSupplier);

        // ── 2. Profile & KPI Cards ───────────────────────────────────────────
        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        };
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28F));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));

        var cardVendor = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 0, 4, 0) };
        cardVendor.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardVendor.Width - 1, cardVendor.Height - 1); };
        var lblVTitle = new Label { Text = "VENDOR PROFILE", Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 8) };
        _lblVendorName = new Label { Text = "— Select a Vendor —", Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = AppTheme.TextPrimary, AutoSize = true, Location = new Point(10, 28) };
        _lblVendorInfo = new Label { Text = "Goods / Phone: —", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 56) };
        cardVendor.Controls.AddRange(new Control[] { lblVTitle, _lblVendorName, _lblVendorInfo });

        var cardPayable = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(2, 0, 2, 0) };
        cardPayable.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardPayable.Width - 1, cardPayable.Height - 1); };
        var lblBalTitle = new Label { Text = "CURRENT PAYABLE BALANCE", Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 8) };
        _lblCurrentPayable = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = AppTheme.AccentDanger, AutoSize = true, Location = new Point(10, 28) };
        _lblPayableStatus = new Label { Text = "Settled", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 58) };
        cardPayable.Controls.AddRange(new Control[] { lblBalTitle, _lblCurrentPayable, _lblPayableStatus });

        var cardBills = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(2, 0, 2, 0) };
        cardBills.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardBills.Width - 1, cardBills.Height - 1); };
        var lblBillsTitle = new Label { Text = "TOTAL BILLS / PURCHASES (DR)", Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = AppTheme.AccentPrimary, AutoSize = true, Location = new Point(10, 8) };
        _lblTotalBills = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 13.5f, FontStyle.Bold), ForeColor = AppTheme.AccentPrimary, AutoSize = true, Location = new Point(10, 28) };
        _lblTotalBillsSub = new Label { Text = "0 Bills", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 58) };
        cardBills.Controls.AddRange(new Control[] { lblBillsTitle, _lblTotalBills, _lblTotalBillsSub });

        var cardPaid = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.BackgroundCard, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(4, 0, 0, 0) };
        cardPaid.Paint += (s, e) => { using var pen = new Pen(AppTheme.BorderDefault, 1f); e.Graphics.DrawRectangle(pen, 0, 0, cardPaid.Width - 1, cardPaid.Height - 1); };
        var lblPaidTitle = new Label { Text = "TOTAL PAID TO VENDOR (CR)", Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, AutoSize = true, Location = new Point(10, 8) };
        _lblTotalPaid = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 13.5f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, AutoSize = true, Location = new Point(10, 28) };
        _lblTotalPaidSub = new Label { Text = "0 Payments", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, AutoSize = true, Location = new Point(10, 58) };
        cardPaid.Controls.AddRange(new Control[] { lblPaidTitle, _lblTotalPaid, _lblTotalPaidSub });

        kpiPanel.Controls.Add(cardVendor, 0, 0);
        kpiPanel.Controls.Add(cardPayable, 1, 0);
        kpiPanel.Controls.Add(cardBills, 2, 0);
        kpiPanel.Controls.Add(cardPaid, 3, 0);

        // ── 3. Filter & Action Toolbar ───────────────────────────────────────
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
        _cmbPeriod.Items.AddRange(new object[] { "All Time", "Today", "Last 30 Days", "This Month", "Last Month", "This Year" });
        _cmbPeriod.SelectedIndex = 0;

        var lblFrom = new Label { Text = "From:", AutoSize = true, Margin = new Padding(0, 9, 2, 0), ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _dtFrom = new DateTimePicker { Width = 100, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddMonths(-1), Font = AppTheme.FontBody, Margin = new Padding(0, 5, 8, 0), Enabled = false };

        var lblTo = new Label { Text = "To:", AutoSize = true, Margin = new Padding(0, 9, 2, 0), ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _dtTo = new DateTimePicker { Width = 100, Format = DateTimePickerFormat.Short, Value = DateTime.Today, Font = AppTheme.FontBody, Margin = new Padding(0, 5, 12, 0), Enabled = false };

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
                    case "Today": _dtFrom.Value = now; _dtTo.Value = now; break;
                    case "Last 30 Days": _dtFrom.Value = now.AddDays(-30); _dtTo.Value = now; break;
                    case "This Month": _dtFrom.Value = new DateTime(now.Year, now.Month, 1); _dtTo.Value = now; break;
                    case "Last Month":
                        var lm = now.AddMonths(-1);
                        _dtFrom.Value = new DateTime(lm.Year, lm.Month, 1);
                        _dtTo.Value = new DateTime(lm.Year, lm.Month, DateTime.DaysInMonth(lm.Year, lm.Month));
                        break;
                    case "This Year": _dtFrom.Value = new DateTime(now.Year, 1, 1); _dtTo.Value = now; break;
                }
            }
            _isUpdatingDates = false;
            await LoadLedgerDataAsync();
        };

        _dtFrom.ValueChanged += async (_, _) => { if (!_isUpdatingDates && _dtFrom.Enabled) await LoadLedgerDataAsync(); };
        _dtTo.ValueChanged += async (_, _) => { if (!_isUpdatingDates && _dtTo.Enabled) await LoadLedgerDataAsync(); };

        _btnRefresh = new Button { Text = "🔄 Refresh", Width = 96, Height = 34, Margin = new Padding(4, 2, 8, 0) };
        AppTheme.StyleSecondaryButton(_btnRefresh);
        _btnRefresh.Click += async (_, _) => await LoadLedgerDataAsync();

        _btnPayVendor = new Button { Text = "💳 Record Payment", Width = 148, Height = 34, Margin = new Padding(4, 2, 8, 0) };
        AppTheme.StyleCustomColorButton(_btnPayVendor, AppTheme.AccentSuccess);
        _btnPayVendor.Click += async (_, _) => await RecordVendorPaymentAsync();

        _btnExport = new Button { Text = "📄 Export PDF", Width = 128, Height = 34, Margin = new Padding(4, 2, 0, 0) };
        AppTheme.StylePrimaryButton(_btnExport);
        _btnExport.Click += (_, _) => OpenExportDialog();

        filterPanel.Controls.AddRange(new Control[] { _cmbPeriod, lblFrom, _dtFrom, lblTo, _dtTo, _btnRefresh, _btnPayVendor, _btnExport });

        // ── 4. DataGridView ──────────────────────────────────────────────────
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };
        AppTheme.StyleDataGridView(_grid);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColDate", HeaderText = "Date", FillWeight = 13 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColType", HeaderText = "Type", FillWeight = 11 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColRef", HeaderText = "Reference", FillWeight = 15 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColDesc", HeaderText = "Description / Items", FillWeight = 31 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColDebit", HeaderText = "Bill (Dr)", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColCredit", HeaderText = "Paid (Cr)", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColBalance", HeaderText = "Balance", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });

        _grid.CellDoubleClick += Grid_CellDoubleClick;

        root.Controls.Add(pnlHeader, 0, 0);
        root.Controls.Add(pnlSearch, 0, 1);
        root.Controls.Add(kpiPanel, 0, 2);
        root.Controls.Add(filterPanel, 0, 3);
        root.Controls.Add(_grid, 0, 4);

        Controls.Add(root);

        Load += async (_, _) => await LoadSuppliersAsync();
    }

    public async Task LoadSuppliersAsync()
    {
        try
        {
            _allSuppliers = (await _supplierService.GetAllAsync()).OrderBy(s => s.Name).ToList();
            _cmbSupplier.Items.Clear();

            SupplierComboItem? target = null;
            foreach (var sup in _allSuppliers)
            {
                var item = new SupplierComboItem(sup);
                _cmbSupplier.Items.Add(item);
                if (_initialSupplierId.HasValue && sup.Id == _initialSupplierId.Value)
                {
                    target = item;
                }
            }

            if (target != null)
            {
                _cmbSupplier.SelectedItem = target;
            }
            else if (_cmbSupplier.Items.Count > 0)
            {
                _cmbSupplier.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load vendors: {ex.Message}");
        }
    }

    private async Task LoadLedgerDataAsync()
    {
        if (_selectedSupplier == null) return;

        try
        {
            DateTime? from = _dtFrom.Enabled ? _dtFrom.Value.Date : null;
            DateTime? to = _dtTo.Enabled ? _dtTo.Value.Date : null;

            _currentLedger = await _supplierService.GetVendorLedgerAsync(_selectedSupplier.Id, from, to);
            if (_currentLedger == null) return;

            _lblVendorName.Text = _currentLedger.SupplierName;
            string goods = string.IsNullOrWhiteSpace(_currentLedger.SupplierOf) ? "General" : _currentLedger.SupplierOf;
            string phone = string.IsNullOrWhiteSpace(_currentLedger.Phone) ? "No Phone" : _currentLedger.Phone;
            _lblVendorInfo.Text = $"{goods}  •  {phone}";

            _lblCurrentPayable.Text = _currentLedger.Summary.FormattedCurrentPayable;
            _lblCurrentPayable.ForeColor = _currentLedger.Summary.CurrentPayable > 0
                ? AppTheme.AccentDanger
                : AppTheme.AccentSuccess;
            _lblPayableStatus.Text = _currentLedger.DueDate.HasValue
                ? $"Due Date: {_currentLedger.DueDate.Value:dd MMM yyyy}"
                : (_currentLedger.Summary.HasPayable ? "Outstanding Payable" : "Account Cleared");

            _lblTotalBills.Text = _currentLedger.Summary.FormattedTotalBills;
            _lblTotalBillsSub.Text = $"{_currentLedger.Summary.TotalBillsCount} Bills";

            _lblTotalPaid.Text = _currentLedger.Summary.FormattedTotalPaid;
            _lblTotalPaidSub.Text = $"{_currentLedger.Summary.TotalPaymentsCount} Payments";

            _grid.Rows.Clear();

            if (_currentLedger.OpeningBalance != 0)
            {
                int rOpen = _grid.Rows.Add("—", "Opening", "OPENING", "Opening Balance Brought Forward", "—", "—", $"PKR {_currentLedger.OpeningBalance:N0}");
                _grid.Rows[rOpen].DefaultCellStyle.Font = new Font(AppTheme.FontBody, FontStyle.Italic);
            }

            foreach (var entry in _currentLedger.Entries)
            {
                string desc = entry.Description;
                if (entry.Items != null && entry.Items.Count > 0)
                {
                    var preview = string.Join(", ", entry.Items.Take(2).Select(i => $"{i.ProductName} ×{i.Quantity}"));
                    if (entry.Items.Count > 2) preview += $" (+{entry.Items.Count - 2} more)";
                    desc = $"{entry.Description} [{preview}]";
                }

                int rowIdx = _grid.Rows.Add(
                    entry.Date.ToString("dd MMM yyyy"),
                    entry.EntryType.ToString(),
                    entry.Reference,
                    desc,
                    entry.FormattedDebit,
                    entry.FormattedCredit,
                    entry.FormattedRunningBalance
                );

                var row = _grid.Rows[rowIdx];
                row.Tag = entry;
                if (entry.Credit > 0)
                    row.Cells["ColCredit"].Style.ForeColor = AppTheme.AccentSuccess;
                if (entry.Debit > 0)
                    row.Cells["ColDebit"].Style.ForeColor = AppTheme.AccentPrimary;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error loading vendor ledger: {ex.Message}");
        }
    }

    private void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
        if (_grid.Rows[e.RowIndex].Tag is not VendorLedgerEntryDto entry) return;

        if (entry.Items == null || entry.Items.Count == 0)
        {
            UIHelper.ShowInfo($"{entry.Reference}\n{entry.Description}\nDate: {entry.Date:dd MMM yyyy hh:mm tt}", "Ledger Entry Details");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"Reference: {entry.Reference}");
        sb.AppendLine($"Date: {entry.Date:dd MMM yyyy}");
        sb.AppendLine($"Description: {entry.Description}");
        sb.AppendLine(new string('─', 44));
        foreach (var item in entry.Items)
        {
            string v = string.IsNullOrWhiteSpace(item.VariantDetails) ? "" : $" ({item.VariantDetails})";
            sb.AppendLine($"• {item.ProductName}{v}  ×{item.Quantity}  @ PKR {item.UnitPrice:N0}  =  PKR {item.TotalPrice:N0}");
        }
        UIHelper.ShowInfo(sb.ToString(), "Itemized Bill Details");
    }

    private async Task RecordVendorPaymentAsync()
    {
        if (_selectedSupplier == null)
        {
            UIHelper.ShowWarning("Please select a vendor first.");
            return;
        }

        var latest = await _supplierService.GetByIdAsync(_selectedSupplier.Id);
        if (latest == null) return;

        decimal pendingForDialog = _currentLedger != null && _currentLedger.Summary.CurrentPayable > 0
            ? _currentLedger.Summary.CurrentPayable
            : latest.TotalPendingAmount;

        if (pendingForDialog <= 0)
        {
            UIHelper.ShowWarning($"Vendor '{latest.Name}' already has 0 pending balance.");
            return;
        }

        using var dlg = new SupplierPaymentDialog(latest.Name, latest.TotalAmount, latest.TotalPaidAmount, pendingForDialog);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            decimal paidAmount = dlg.AmountToPay;
            decimal remainingAmount = Math.Max(0, pendingForDialog - paidAmount);

            latest.TotalPaidAmount += paidAmount;
            latest.TotalPendingAmount = Math.Max(0, latest.TotalPendingAmount - paidAmount);
            if (latest.TotalPendingAmount == 0)
            {
                latest.DueDate = null;
            }

            await _supplierService.UpdateAsync(latest);
            await _supplierService.RecordClearHistoryAsync(new SupplierHistoryDto
            {
                SupplierId = latest.Id,
                SupplierName = latest.Name,
                SupplierOf = latest.SupplierOf,
                Phone = latest.Phone,
                TotalAmount = latest.TotalAmount,
                ClearedAmount = paidAmount,
                RemainingAmount = remainingAmount,
                TotalPaidAmount = latest.TotalPaidAmount,
                ReceivedBy = dlg.ReceivedBy,
                Status = remainingAmount == 0 ? "Fully Cleared" : "Partially Cleared"
            });

            await LoadSuppliersAsync();
            await LoadLedgerDataAsync();
        }
    }

    private void OpenExportDialog()
    {
        if (_currentLedger == null)
        {
            UIHelper.ShowWarning("Please select a vendor first to export their ledger.");
            return;
        }

        using var dlg = new VendorLedgerExportDialog(_currentLedger, _serviceProvider);
        dlg.ShowDialog(this);
    }

    private sealed class SupplierComboItem
    {
        public SupplierDto Supplier { get; }
        public SupplierComboItem(SupplierDto supplier) => Supplier = supplier;
        public override string ToString() =>
            string.IsNullOrWhiteSpace(Supplier.Phone)
                ? Supplier.Name
                : $"{Supplier.Name} ({Supplier.Phone})";
    }
}
