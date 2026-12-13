using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Expenses;

public sealed class ExpenseAdjustmentDialog : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IExpenseService _expenseService;
    private readonly ISaleService _saleService;

    private RadioButton _rbToday = null!;
    private RadioButton _rbMonth = null!;

    private Label _lblSalesSource = null!;
    private Label _lblGrossSales = null!;
    private Label _lblTotalExpense = null!;
    private Label _lblNetBalance = null!;

    private TextBox _txtAdjustmentAmount = null!;
    private TextBox _txtAdjustmentNotes = null!;
    private Button _btnConfirm = null!;
    private Button _btnCancel = null!;

    private decimal _todaySales = 0m;
    private decimal _monthSales = 0m;
    private decimal _todayUnadjustedExpenses = 0m;
    private decimal _monthUnadjustedExpenses = 0m;

    public ExpenseAdjustmentDialog(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _expenseService = serviceProvider.GetRequiredService<IExpenseService>();
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        InitializeComponent();
        Load += async (s, e) => await LoadSalesAndExpensesAsync();
    }

    private void InitializeComponent()
    {
        Text = "HS fitness & sports — Expense Adjustment from Sales";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(580, 680);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(26), BackColor = AppTheme.BackgroundDark };

        var lblTitle = new Label
        {
            Text = "⚖️ Adjust Expense from Sales Revenue",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(26, 16)
        };

        var lblSubtitle = new Label
        {
            Text = "Settle pending operational store expenses directly against daily cash drawer or monthly sales turnover.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(26, 48)
        };

        int y = 84;

        // 1. Source Selection Group Card
        var pnlSource = new Panel
        {
            Size = new Size(510, 105),
            Location = new Point(26, y),
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(16)
        };
        pnlSource.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlSource.Width - 1, pnlSource.Height - 1);
        };

        var lblSourceTitle = new Label
        {
            Text = "Choose Revenue Source to Settle Expenses Against:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(14, 10),
            AutoSize = true
        };

        _rbToday = new RadioButton
        {
            Text = "Adjust Today's Expenses against Today's Sales (Cash in Register)",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(16, 36),
            Size = new Size(470, 26),
            Checked = true,
            Cursor = Cursors.Hand
        };
        _rbToday.CheckedChanged += (s, e) => { if (_rbToday.Checked) UpdateCalculations(); };

        _rbMonth = new RadioButton
        {
            Text = "Adjust Full Month's Expenses against Monthly Sales Revenue",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(16, 66),
            Size = new Size(470, 26),
            Cursor = Cursors.Hand
        };
        _rbMonth.CheckedChanged += (s, e) => { if (_rbMonth.Checked) UpdateCalculations(); };

        pnlSource.Controls.AddRange(new Control[] { lblSourceTitle, _rbToday, _rbMonth });

        y += 118;

        // 2. Live Calculation Preview Card
        var pnlPreview = new Panel
        {
            Size = new Size(510, 160),
            Location = new Point(26, y),
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(16)
        };
        pnlPreview.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(AppTheme.AccentPrimary);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, pnlPreview.Height);

            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlPreview.Width - 1, pnlPreview.Height - 1);
        };

        _lblSalesSource = new Label
        {
            Text = "📊 Financial Settlement Summary",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(16, 12),
            AutoSize = true
        };

        var lblGrossText = new Label { Text = "Gross Sales Revenue:", Location = new Point(16, 42), Font = AppTheme.FontBody, ForeColor = AppTheme.TextSecondary, AutoSize = true };
        _lblGrossSales = new Label { Text = "PKR 0.00", Location = new Point(320, 42), Font = AppTheme.FontBodyBold, ForeColor = AppTheme.AccentSuccess, AutoSize = true, TextAlign = ContentAlignment.MiddleRight };

        var lblExpText = new Label { Text = "Pending Unadjusted Expense:", Location = new Point(16, 72), Font = AppTheme.FontBody, ForeColor = AppTheme.TextSecondary, AutoSize = true };
        _lblTotalExpense = new Label { Text = "- PKR 0.00", Location = new Point(320, 72), Font = AppTheme.FontBodyBold, ForeColor = AppTheme.AccentDanger, AutoSize = true, TextAlign = ContentAlignment.MiddleRight };

        var lblDivider = new Label { Text = "───────────────────────────────────────────────", Location = new Point(16, 95), Font = AppTheme.FontSmall, ForeColor = AppTheme.BorderDefault, AutoSize = true };

        var lblNetText = new Label { Text = "Net Remaining Sales:", Location = new Point(16, 120), Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextPrimary, AutoSize = true };
        _lblNetBalance = new Label { Text = "PKR 0.00", Location = new Point(320, 120), Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = AppTheme.AccentPrimary, AutoSize = true, TextAlign = ContentAlignment.MiddleRight };

        pnlPreview.Controls.AddRange(new Control[] { _lblSalesSource, lblGrossText, _lblGrossSales, lblExpText, _lblTotalExpense, lblDivider, lblNetText, _lblNetBalance });

        y += 175;

        // 3. Amount to Adjust Input
        var lblAdjAmt = new Label { Text = "Amount to Adjust (PKR) *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(26, y) };
        _txtAdjustmentAmount = new TextBox { Width = 510, Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = AppTheme.AccentDanger };
        var pnlAdjAmt = AppTheme.WrapInputPanel(_txtAdjustmentAmount, "0.00");
        pnlAdjAmt.Location = new Point(26, y + 22);
        pnlAdjAmt.Width = 510;
        _txtAdjustmentAmount.TextChanged += (s, e) => RecalculateCustomAmount();

        y += 76;

        // 4. Notes / Reason
        var lblNotes = new Label { Text = "Adjustment Notes / Remarks (Optional)", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(26, y) };
        _txtAdjustmentNotes = new TextBox { Width = 510, Height = 48, Multiline = true, Font = AppTheme.FontBody, PlaceholderText = "e.g., Deducted electricity bill / shop expense from daily counter cash" };
        _txtAdjustmentNotes.Location = new Point(26, y + 22);

        y += 84;

        // 5. Action Buttons
        _btnCancel = new Button { Text = "Cancel", Width = 110, Height = 42, Location = new Point(286, y) };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnConfirm = new Button { Text = "✅ Confirm Settlement", Width = 190, Height = 42, Location = new Point(406, y) };
        AppTheme.StylePrimaryButton(_btnConfirm);
        _btnConfirm.Click += async (_, __) => await ConfirmAdjustmentAsync();

        container.Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            pnlSource,
            pnlPreview,
            lblAdjAmt, pnlAdjAmt,
            lblNotes, _txtAdjustmentNotes,
            _btnCancel, _btnConfirm
        });

        Controls.Add(container);
    }

    private async Task LoadSalesAndExpensesAsync()
    {
        try
        {
            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);

            // Fetch Sales
            var dashData = await _saleService.GetDashboardDataAsync();
            _todaySales = dashData.TodaySales;
            _monthSales = dashData.MonthlySales;

            // Fetch Unadjusted Expenses
            var todayExpList = await _expenseService.GetByDateRangeAsync(today, today.AddDays(1).AddSeconds(-1));
            _todayUnadjustedExpenses = todayExpList.Where(e => !e.IsAdjusted).Sum(e => e.Amount);

            var monthExpList = await _expenseService.GetByDateRangeAsync(monthStart, today.AddDays(1).AddSeconds(-1));
            _monthUnadjustedExpenses = monthExpList.Where(e => !e.IsAdjusted).Sum(e => e.Amount);

            UpdateCalculations();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to fetch sales/expense figures: {ex.Message}");
        }
    }

    private void UpdateCalculations()
    {
        bool isToday = _rbToday.Checked;
        decimal grossSales = isToday ? _todaySales : _monthSales;
        decimal pendingExpense = isToday ? _todayUnadjustedExpenses : _monthUnadjustedExpenses;

        _lblSalesSource.Text = isToday ? "📊 Financial Settlement (Today's Cash in Register)" : "📊 Financial Settlement (This Month's Sales Revenue)";
        _lblGrossSales.Text = UIHelper.FormatCurrency(grossSales);
        _lblTotalExpense.Text = $"- {UIHelper.FormatCurrency(pendingExpense)}";

        _txtAdjustmentAmount.Text = pendingExpense.ToString("0.##");
        _txtAdjustmentNotes.Text = isToday
            ? $"Settled today's store expenses of {UIHelper.FormatCurrency(pendingExpense)} against today's cash register."
            : $"Settled full month's store expenses of {UIHelper.FormatCurrency(pendingExpense)} against monthly sales revenue.";

        decimal net = grossSales - pendingExpense;
        _lblNetBalance.Text = UIHelper.FormatCurrency(net);
        _lblNetBalance.ForeColor = net >= 0 ? AppTheme.AccentSuccess : AppTheme.AccentDanger;
    }

    private void RecalculateCustomAmount()
    {
        if (decimal.TryParse(_txtAdjustmentAmount.Text.Trim(), out decimal customAmount))
        {
            bool isToday = _rbToday.Checked;
            decimal grossSales = isToday ? _todaySales : _monthSales;
            _lblTotalExpense.Text = $"- {UIHelper.FormatCurrency(customAmount)}";

            decimal net = grossSales - customAmount;
            _lblNetBalance.Text = UIHelper.FormatCurrency(net);
            _lblNetBalance.ForeColor = net >= 0 ? AppTheme.AccentSuccess : AppTheme.AccentDanger;
        }
    }

    private async Task ConfirmAdjustmentAsync()
    {
        if (!decimal.TryParse(_txtAdjustmentAmount.Text.Trim(), out decimal adjustAmount) || adjustAmount <= 0)
        {
            UIHelper.ShowWarning("Please enter a valid positive adjustment amount.");
            _txtAdjustmentAmount.Focus();
            return;
        }

        string sourceName = _rbToday.Checked ? "Today's Sales (Cash in Register)" : "This Month's Sales Revenue";
        decimal grossSales = _rbToday.Checked ? _todaySales : _monthSales;
        decimal netRemaining = grossSales - adjustAmount;

        var message =
            $"Please confirm the following Expense Settlement:\n\n" +
            $"• Settle Against: {sourceName}\n" +
            $"• Gross Sales: {UIHelper.FormatCurrency(grossSales)}\n" +
            $"• Expense Deducted: {UIHelper.FormatCurrency(adjustAmount)}\n" +
            $"• Net Remaining Sales: {UIHelper.FormatCurrency(netRemaining)}\n\n" +
            $"Notes: {_txtAdjustmentNotes.Text.Trim()}\n\n" +
            $"Do you want to proceed and mark pending expenses as adjusted/settled?";

        if (!UIHelper.Confirm(message, "Confirm Expense Settlement"))
            return;

        try
        {
            var today = DateTime.Today;
            var startDate = _rbToday.Checked ? today : new DateTime(today.Year, today.Month, 1);
            var endDate = today.AddDays(1).AddSeconds(-1);

            int adjustedCount = await _expenseService.AdjustExpensesAsync(startDate, endDate, _rbToday.Checked ? "Today's Sales" : "Month's Sales", _txtAdjustmentNotes.Text.Trim());

            UIHelper.ShowSuccess(
                $"Expense settlement completed successfully!\n\n" +
                $"• Total Records Settled: {adjustedCount}\n" +
                $"• Deducted Amount: {UIHelper.FormatCurrency(adjustAmount)}\n" +
                $"• Settled From: {sourceName}\n" +
                $"• Net Remaining Sales: {UIHelper.FormatCurrency(netRemaining)}"
            );

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Adjustment failed: {ex.Message}");
        }
    }
}
