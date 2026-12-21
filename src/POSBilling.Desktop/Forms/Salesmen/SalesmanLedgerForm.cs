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

namespace POSBilling.Desktop.Forms.Salesmen;

public sealed class SalesmanLedgerForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISalesmanService _salesmanService;
    private readonly ISalesmanLedgerService _ledgerService;
    private readonly int? _initialSalesmanId;

    private ComboBox _cmbSalesman = null!;
    private DateTimePicker _dtpMonth = null!;
    private Label _lblBaseSalary = null!;
    private Label _lblCommission = null!;
    private Label _lblAdvances = null!;
    private Label _lblFines = null!;
    private Label _lblNetPayable = null!;
    private DataGridView _gridLedger = null!;
    private DataGridView _gridSales = null!;
    private SalesmanMonthlyStatementDto? _currentStatement;
    private bool _isLoading;

    public SalesmanLedgerForm(IServiceProvider serviceProvider, int? initialSalesmanId = null)
    {
        _serviceProvider = serviceProvider;
        _salesmanService = serviceProvider.GetRequiredService<ISalesmanService>();
        _ledgerService = serviceProvider.GetRequiredService<ISalesmanLedgerService>();
        _initialSalesmanId = initialSalesmanId;

        InitializeComponent();
        Load += async (_, __) => await LoadSalesmenAndStatementAsync();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Salesman Ledger, Advances, Fines & Payroll";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1180, 760);
        MinimumSize = new Size(980, 620);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(16),
            BackColor = AppTheme.BackgroundDark
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 0: Header
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));  // 1: Filter bar
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88F));  // 2: KPI cards
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // 3: Quick action buttons
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // 4: Tabs (Ledger / Sales)

        // 0. Header
        var pnlHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlHeader.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pnlHeader.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pnlHeader.Controls.Add(new Label
        {
            Text = "📒 Salesman Payroll, Advances, Fines & Commission Ledger",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 2)
        }, 0, 0);
        pnlHeader.Controls.Add(new Label
        {
            Text = "Net Payable = Base Salary + Earned Commission + Bonuses − Advances − Fines − Already Paid",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(2, 0, 0, 0)
        }, 0, 1);

        // 1. Filter Bar
        var pnlFilter = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlFilter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pnlFilter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlFilter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pnlFilter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210F));
        pnlFilter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135F));
        pnlFilter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170F));

        pnlFilter.Controls.Add(new Label
        {
            Text = "Salesman:",
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 8, 0),
            UseMnemonic = false
        }, 0, 0);
        _cmbSalesman = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 2, 14, 2)
        };
        _cmbSalesman.SelectedIndexChanged += async (_, __) => { if (!_isLoading) await RefreshStatementAsync(); };
        pnlFilter.Controls.Add(_cmbSalesman, 1, 0);

        pnlFilter.Controls.Add(new Label
        {
            Text = "Month:",
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 8, 0),
            UseMnemonic = false
        }, 2, 0);
        _dtpMonth = new DateTimePicker
        {
            Dock = DockStyle.Fill,
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "MMMM yyyy",
            ShowUpDown = true,
            Font = AppTheme.FontBody,
            Margin = new Padding(0, 2, 12, 2)
        };
        _dtpMonth.ValueChanged += async (_, __) => { if (!_isLoading) await RefreshStatementAsync(); };
        pnlFilter.Controls.Add(_dtpMonth, 3, 0);

        var btnRefresh = new Button { Text = "🔄 Refresh", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 8, 1), UseMnemonic = false };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (_, __) => await RefreshStatementAsync();
        pnlFilter.Controls.Add(btnRefresh, 4, 0);

        var btnPdf = new Button { Text = "🖨 Export PDF", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 1), UseMnemonic = false };
        AppTheme.StylePrimaryButton(btnPdf);
        btnPdf.Click += (_, __) => ExportPdfStatement();
        pnlFilter.Controls.Add(btnPdf, 5, 0);

        // 2. KPI Cards
        var pnlKpi = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        };
        for (int i = 0; i < 5; i++)
            pnlKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));

        _lblBaseSalary = new Label { Text = "PKR 0" };
        _lblCommission = new Label { Text = "PKR 0" };
        _lblAdvances = new Label { Text = "PKR 0" };
        _lblFines = new Label { Text = "PKR 0" };
        _lblNetPayable = new Label { Text = "PKR 0" };

        pnlKpi.Controls.Add(BuildKpiCard("Base Salary", AppTheme.NavyPrimary, _lblBaseSalary), 0, 0);
        pnlKpi.Controls.Add(BuildKpiCard("Commission Earned", AppTheme.AccentSuccess, _lblCommission), 1, 0);
        pnlKpi.Controls.Add(BuildKpiCard("Advances Taken", AppTheme.AccentWarning, _lblAdvances), 2, 0);
        pnlKpi.Controls.Add(BuildKpiCard("Fines Imposed", AppTheme.AccentDanger, _lblFines), 3, 0);
        pnlKpi.Controls.Add(BuildKpiCard("Net Payable Balance", AppTheme.AccentPrimary, _lblNetPayable, last: true), 4, 0);

        // 3. Quick Actions Bar
        var pnlActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 4)
        };

        Button MakeActionBtn(string text, Color? fg = null, bool primary = false)
        {
            var b = new Button { Text = text, AutoSize = true, Height = 38, Padding = new Padding(12, 0, 12, 0), Margin = new Padding(0, 0, 8, 0), UseMnemonic = false };
            if (primary) AppTheme.StylePrimaryButton(b);
            else AppTheme.StyleSecondaryButton(b);
            if (fg.HasValue) b.ForeColor = fg.Value;
            b.Font = AppTheme.FontBodyBold;
            return b;
        }

        var btnAdvance = MakeActionBtn("💵 Give Advance", AppTheme.AccentWarning);
        btnAdvance.Click += async (_, __) => await AddLedgerEntryDialogAsync(SalesmanLedgerType.AdvanceSalary);

        var btnFine = MakeActionBtn("⚠ Impose Fine", AppTheme.AccentDanger);
        btnFine.Click += async (_, __) => await AddLedgerEntryDialogAsync(SalesmanLedgerType.Fine);

        var btnBonus = MakeActionBtn("🎁 Add Bonus", AppTheme.AccentSuccess);
        btnBonus.Click += async (_, __) => await AddLedgerEntryDialogAsync(SalesmanLedgerType.Bonus);

        var btnSettle = MakeActionBtn("✅ Pay / Settle Salary", null, primary: true);
        btnSettle.Click += async (_, __) => await AddLedgerEntryDialogAsync(SalesmanLedgerType.SalaryPaid);

        var btnDeleteEntry = MakeActionBtn("🗑 Delete Entry", AppTheme.AccentDanger);
        btnDeleteEntry.Click += async (_, __) => await DeleteSelectedEntryAsync();

        pnlActions.Controls.AddRange(new Control[] { btnAdvance, btnFine, btnBonus, btnSettle, btnDeleteEntry });

        // 4. Tabs: Ledger Entries & Sales Commission Breakdown
        var tabs = new TabControl { Dock = DockStyle.Fill, Font = AppTheme.FontBody };
        var tabLedger = new TabPage("📒 Advances, Fines & Salary History") { BackColor = AppTheme.BackgroundDark, Padding = new Padding(6) };
        var tabSales = new TabPage("🧾 Sales & Commission Breakdown") { BackColor = AppTheme.BackgroundDark, Padding = new Padding(6) };

        _gridLedger = BuildStyledGrid();
        _gridLedger.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Visible = false });
        _gridLedger.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Date", FillWeight = 90 });
        _gridLedger.Columns.Add(new DataGridViewTextBoxColumn { Name = "Type", HeaderText = "Entry Type", FillWeight = 115 });
        _gridLedger.Columns.Add(new DataGridViewTextBoxColumn { Name = "Amount", HeaderText = "Amount", FillWeight = 95 });
        _gridLedger.Columns.Add(new DataGridViewTextBoxColumn { Name = "ExpenseSync", HeaderText = "Expense Sync", FillWeight = 120 });
        _gridLedger.Columns.Add(new DataGridViewTextBoxColumn { Name = "Notes", HeaderText = "Reason / Notes", FillWeight = 230 });
        tabLedger.Controls.Add(_gridLedger);

        _gridSales = BuildStyledGrid();
        _gridSales.Columns.Add(new DataGridViewTextBoxColumn { Name = "Invoice", HeaderText = "Invoice #", FillWeight = 135 });
        _gridSales.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Sale Date", FillWeight = 115 });
        _gridSales.Columns.Add(new DataGridViewTextBoxColumn { Name = "Units", HeaderText = "Units", FillWeight = 65 });
        _gridSales.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Sale Total", FillWeight = 100 });
        _gridSales.Columns.Add(new DataGridViewTextBoxColumn { Name = "Profit", HeaderText = "Profit", FillWeight = 100 });
        _gridSales.Columns.Add(new DataGridViewTextBoxColumn { Name = "Commission", HeaderText = "Commission", FillWeight = 105 });
        tabSales.Controls.Add(_gridSales);

        tabs.TabPages.Add(tabLedger);
        tabs.TabPages.Add(tabSales);

        root.Controls.Add(pnlHeader, 0, 0);
        root.Controls.Add(pnlFilter, 0, 1);
        root.Controls.Add(pnlKpi, 0, 2);
        root.Controls.Add(pnlActions, 0, 3);
        root.Controls.Add(tabs, 0, 4);

        Controls.Add(root);
    }

    private static DataGridView BuildStyledGrid() => new()
    {
        Dock = DockStyle.Fill,
        BackgroundColor = AppTheme.BackgroundCard,
        BorderStyle = BorderStyle.FixedSingle,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        ReadOnly = true,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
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

    private static Panel BuildKpiCard(string title, Color accent, Label valLabel, bool last = false)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(0, 0, last ? 0 : 8, 0),
            Padding = new Padding(10, 8, 10, 8)
        };
        card.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            using var bar = new SolidBrush(accent);
            e.Graphics.FillRectangle(bar, 0, 0, 4, card.Height);
        };
        var lblTitle = new Label
        {
            Text = title,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 8),
            AutoSize = true
        };
        valLabel.Font = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(12, 30);
        valLabel.AutoSize = true;

        card.Controls.Add(lblTitle);
        card.Controls.Add(valLabel);
        return card;
    }

    private async Task LoadSalesmenAndStatementAsync()
    {
        _isLoading = true;
        try
        {
            var salesmen = (await _salesmanService.GetAllAsync()).ToList();
            _cmbSalesman.DataSource = null;
            _cmbSalesman.DisplayMember = nameof(SalesmanDto.Name);
            _cmbSalesman.ValueMember = nameof(SalesmanDto.Id);
            _cmbSalesman.DataSource = salesmen;

            if (_initialSalesmanId.HasValue)
            {
                var idx = salesmen.FindIndex(s => s.Id == _initialSalesmanId.Value);
                if (idx >= 0) _cmbSalesman.SelectedIndex = idx;
            }
        }
        finally
        {
            _isLoading = false;
        }

        await RefreshStatementAsync();
    }

    private async Task RefreshStatementAsync()
    {
        if (_cmbSalesman.SelectedValue is not int salesmanId || salesmanId <= 0)
            return;

        try
        {
            var dt = _dtpMonth.Value;
            _currentStatement = await _ledgerService.GetMonthlyStatementAsync(salesmanId, dt.Year, dt.Month);
            var st = _currentStatement;

            _lblBaseSalary.Text = UIHelper.FormatCurrency(st.BaseSalary);
            _lblCommission.Text = UIHelper.FormatCurrency(st.CommissionEarned);
            _lblAdvances.Text = UIHelper.FormatCurrency(st.TotalAdvances);
            _lblFines.Text = UIHelper.FormatCurrency(st.TotalFines);
            _lblNetPayable.Text = UIHelper.FormatCurrency(st.NetPayable);
            _lblNetPayable.ForeColor = st.NetPayable >= 0 ? AppTheme.AccentPrimary : AppTheme.AccentDanger;

            _gridLedger.Rows.Clear();
            foreach (var e in st.LedgerEntries)
            {
                string typeText = e.EntryType switch
                {
                    SalesmanLedgerType.AdvanceSalary => "💵 Advance Salary",
                    SalesmanLedgerType.Fine => "⚠ Fine Imposed",
                    SalesmanLedgerType.Bonus => "🎁 Bonus",
                    SalesmanLedgerType.SalaryPaid => "✅ Salary Paid",
                    _ => e.EntryType.ToString()
                };
                string sign = e.EntryType == SalesmanLedgerType.Bonus ? "+" : "-";
                string expSync = e.ExpenseId.HasValue ? $"✓ Expense #{e.ExpenseId}" : "—";

                _gridLedger.Rows.Add(
                    e.Id,
                    e.EntryDate.ToString("yyyy-MM-dd"),
                    typeText,
                    $"{sign}{UIHelper.FormatCurrency(e.Amount)}",
                    expSync,
                    string.IsNullOrWhiteSpace(e.Notes) ? "—" : e.Notes
                );
            }

            _gridSales.Rows.Clear();
            foreach (var s in st.SalesBreakdown)
            {
                _gridSales.Rows.Add(
                    s.InvoiceNumber,
                    s.SaleDate.ToString("yyyy-MM-dd HH:mm"),
                    s.UnitsSold.ToString("N0"),
                    UIHelper.FormatCurrency(s.SaleTotal),
                    UIHelper.FormatCurrency(s.SaleProfit),
                    UIHelper.FormatCurrency(s.CommissionEarned)
                );
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load salesman ledger: {ex.Message}");
        }
    }

    private async Task AddLedgerEntryDialogAsync(SalesmanLedgerType entryType)
    {
        if (_cmbSalesman.SelectedItem is not SalesmanDto salesman)
        {
            UIHelper.ShowWarning("Please select a salesman first.");
            return;
        }

        string title = entryType switch
        {
            SalesmanLedgerType.AdvanceSalary => $"Give Advance Salary — {salesman.Name}",
            SalesmanLedgerType.Fine => $"Impose Fine — {salesman.Name}",
            SalesmanLedgerType.Bonus => $"Add Bonus — {salesman.Name}",
            SalesmanLedgerType.SalaryPaid => $"Pay / Settle Salary — {salesman.Name}",
            _ => "Record Ledger Entry"
        };

        decimal defaultAmount = entryType == SalesmanLedgerType.SalaryPaid && _currentStatement != null && _currentStatement.NetPayable > 0
            ? _currentStatement.NetPayable
            : 0m;

        using var dlg = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Size = new Size(500, 445),
            MinimumSize = new Size(480, 420),
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody
        };

        var dlgRoot = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 9,
            Padding = new Padding(20, 16, 20, 16),
            BackColor = AppTheme.BackgroundDark
        };
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 0: Banner
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 1: Amount label
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));    // 2: Amount input
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 3: Date label
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));    // 4: Date input
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 5: Notes label
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));    // 6: Notes input
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));         // 7: Expense checkbox
        dlgRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));    // 8: Footer buttons

        var pnlDlgBanner = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            BackColor = AppTheme.NavyPrimary,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 0, 0, 12)
        };
        pnlDlgBanner.Controls.Add(new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = AppTheme.SecondaryBackground,
            AutoSize = true,
            UseMnemonic = false,
            Dock = DockStyle.Fill
        });

        var lblAmt = new Label
        {
            Text = "Amount (PKR) *",
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        };
        var numAmt = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Maximum = 10000000,
            DecimalPlaces = 0,
            ThousandsSeparator = true,
            Value = Math.Clamp(defaultAmount, 0m, 10000000m),
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 0, 0, 10)
        };

        var lblDate = new Label
        {
            Text = "Entry Date",
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        };
        var dtpDate = new DateTimePicker
        {
            Dock = DockStyle.Fill,
            Format = DateTimePickerFormat.Short,
            Value = DateTime.Today,
            Font = AppTheme.FontBody,
            Margin = new Padding(0, 0, 0, 10)
        };

        var lblNotes = new Label
        {
            Text = "Reason / Notes",
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        };
        var txtNotes = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody,
            Margin = new Padding(0, 0, 0, 8),
            PlaceholderText = entryType == SalesmanLedgerType.Fine ? "e.g. Late arrival / stock shortage..." : "Optional notes..."
        };

        var chkExpense = new CheckBox
        {
            Text = "Also record in Store Expenses (Salaries)",
            Checked = entryType != SalesmanLedgerType.Fine,
            Visible = entryType != SalesmanLedgerType.Fine,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 8)
        };

        var pnlDlgFooter = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };

        var btnSave = new Button { Text = "💾 Save Entry", Width = 140, Height = 38, Margin = new Padding(0), UseMnemonic = false };
        AppTheme.StylePrimaryButton(btnSave);
        btnSave.Click += (_, __) =>
        {
            if (numAmt.Value <= 0)
            {
                UIHelper.ShowWarning("Amount must be greater than zero.");
                return;
            }
            dlg.DialogResult = DialogResult.OK;
        };

        var btnCancel = new Button { Text = "Cancel", Width = 110, Height = 38, Margin = new Padding(0, 0, 10, 0), UseMnemonic = false };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (_, __) => dlg.DialogResult = DialogResult.Cancel;

        pnlDlgFooter.Controls.Add(btnSave);
        pnlDlgFooter.Controls.Add(btnCancel);

        dlgRoot.Controls.Add(pnlDlgBanner, 0, 0);
        dlgRoot.Controls.Add(lblAmt, 0, 1);
        dlgRoot.Controls.Add(numAmt, 0, 2);
        dlgRoot.Controls.Add(lblDate, 0, 3);
        dlgRoot.Controls.Add(dtpDate, 0, 4);
        dlgRoot.Controls.Add(lblNotes, 0, 5);
        dlgRoot.Controls.Add(txtNotes, 0, 6);
        dlgRoot.Controls.Add(chkExpense, 0, 7);
        dlgRoot.Controls.Add(pnlDlgFooter, 0, 8);

        dlg.Controls.Add(dlgRoot);
        dlg.AcceptButton = btnSave;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            await _ledgerService.AddEntryAsync(new CreateSalesmanLedgerEntryDto(
                SalesmanId: salesman.Id,
                EntryDate: dtpDate.Value,
                EntryType: entryType,
                Amount: numAmt.Value,
                Notes: txtNotes.Text.Trim(),
                RecordAsExpense: entryType != SalesmanLedgerType.Fine && chkExpense.Checked,
                CreatedByUserId: SessionManager.CurrentUserId
            ));
            await RefreshStatementAsync();
            UIHelper.ShowSuccess("Ledger entry saved successfully.");
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to save entry: {ex.Message}");
        }
    }

    private async Task DeleteSelectedEntryAsync()
    {
        if (_gridLedger.CurrentRow == null || _gridLedger.CurrentRow.Cells["Id"].Value is not int entryId)
        {
            UIHelper.ShowWarning("Please select a ledger entry row to delete.");
            return;
        }

        if (MessageBox.Show(
                "Delete this ledger entry? Any linked Store Expense record will also be removed.",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        try
        {
            await _ledgerService.DeleteEntryAsync(entryId);
            await RefreshStatementAsync();
            UIHelper.ShowSuccess("Ledger entry deleted.");
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to delete entry: {ex.Message}");
        }
    }

    private void ExportPdfStatement()
    {
        if (_currentStatement == null)
        {
            UIHelper.ShowWarning("No statement loaded to export.");
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Title = "Save Salesman Monthly Statement PDF",
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"WWM-Salesman-{_currentStatement.SalesmanName.Replace(" ", "_")}-{_currentStatement.Year}-{_currentStatement.Month:D2}.pdf"
        };

        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            var pdfBytes = _ledgerService.GenerateMonthlyStatementPdf(_currentStatement);
            File.WriteAllBytes(sfd.FileName, pdfBytes);
            UIHelper.ShowSuccess($"PDF Statement saved to:\n{sfd.FileName}");
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to export PDF: {ex.Message}");
        }
    }
}
