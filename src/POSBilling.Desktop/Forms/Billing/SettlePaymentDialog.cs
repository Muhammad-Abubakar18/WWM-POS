using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public sealed class SettlePaymentDialog : Form
{
    public PaymentMethod SelectedPaymentMethod { get; private set; } = PaymentMethod.Cash;
    public decimal SettleAmount { get; private set; }

    private readonly TextBox _txtPayAmount;
    private readonly RadioButton _rbCash;
    private readonly RadioButton _rbCard;
    private readonly Label _lblBalancePreview;
    private readonly decimal _outstandingBalance;
    private readonly Button _btnConfirm;

    public SettlePaymentDialog(string invoiceNum, string customerName, decimal totalBill, decimal paidSoFar)
        : this(invoiceNum, customerName, totalBill, paidSoFar, Math.Max(0, totalBill - paidSoFar))
    {
    }

    public SettlePaymentDialog(string invoiceNum, string customerName, decimal totalBill, decimal paidSoFar, decimal outstandingBalance)
    {
        _outstandingBalance = outstandingBalance;

        Text = "Settle Pending Invoice";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(580, 490);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // 1. Top Header Panel
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 74,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 10, 24, 10)
        };
        headerPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = "💳 Settle Pending Invoice",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(22, 10),
            AutoSize = true
        };

        var displayCustomer = string.IsNullOrWhiteSpace(customerName) ? "Walk-in Customer" : customerName;
        var lblMeta = new Label
        {
            Text = $"Invoice #{invoiceNum}   •   Customer: {displayCustomer}",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(24, 42),
            AutoSize = true
        };

        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblMeta);

        // 2. Main Content Area
        var contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark
        };

        // Financial Summary Card
        var summaryCard = new Panel
        {
            Location = new Point(24, 88),
            Size = new Size(532, 70),
            BackColor = AppTheme.BackgroundCard
        };
        summaryCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, summaryCard.Width - 1, summaryCard.Height - 1);
        };

        var tblSummary = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(12, 6, 12, 6)
        };
        tblSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
        tblSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
        tblSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4f));

        var pnlCol1 = BuildMiniMetric("Total Bill", UIHelper.FormatCurrency(totalBill), AppTheme.TextPrimary);
        var pnlCol2 = BuildMiniMetric("Paid So Far", UIHelper.FormatCurrency(paidSoFar), AppTheme.AccentSuccess);
        var pnlCol3 = BuildMiniMetric("Pending Due", UIHelper.FormatCurrency(outstandingBalance), AppTheme.AccentDanger);

        tblSummary.Controls.Add(pnlCol1, 0, 0);
        tblSummary.Controls.Add(pnlCol2, 1, 0);
        tblSummary.Controls.Add(pnlCol3, 2, 0);
        summaryCard.Controls.Add(tblSummary);

        // Payment Amount Input
        var lblAmountTitle = new Label
        {
            Text = "Payment Amount to Settle (PKR) *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 170),
            Size = new Size(532, 20)
        };

        _txtPayAmount = new TextBox
        {
            Location = new Point(24, 194),
            Size = new Size(256, 36),
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            Text = outstandingBalance.ToString("0.##"),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.AccentPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        var btnPayFull = new Button
        {
            Text = "⚡ Full Due",
            Location = new Point(292, 194),
            Size = new Size(120, 32),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnPayFull);
        btnPayFull.Click += (s, e) =>
        {
            _txtPayAmount.Text = outstandingBalance.ToString("0.##");
            _txtPayAmount.Focus();
            _txtPayAmount.SelectAll();
        };

        var btnPayHalf = new Button
        {
            Text = "½ 50%",
            Location = new Point(424, 194),
            Size = new Size(132, 32),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnPayHalf);
        btnPayHalf.Click += (s, e) =>
        {
            _txtPayAmount.Text = (outstandingBalance / 2m).ToString("0.##");
            _txtPayAmount.Focus();
            _txtPayAmount.SelectAll();
        };

        // Live status/balance preview
        _lblBalancePreview = new Label
        {
            Location = new Point(24, 236),
            Size = new Size(532, 28),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            Text = "✓ Full Settlement (Invoice will be marked as Completed)"
        };

        _txtPayAmount.TextChanged += (s, e) => UpdateBalancePreview();

        // Payment Method GroupBox
        var grpMethod = new GroupBox
        {
            Text = " Payment Method ",
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(24, 270),
            Size = new Size(532, 74),
            Font = AppTheme.FontSmall,
            BackColor = AppTheme.BackgroundCard
        };

        _rbCash = new RadioButton
        {
            Text = "💵 Cash Payment",
            Checked = true,
            Location = new Point(24, 26),
            Size = new Size(210, 30),
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Cursor = Cursors.Hand
        };

        _rbCard = new RadioButton
        {
            Text = "💳 Card / Digital Payment",
            Location = new Point(255, 26),
            Size = new Size(250, 30),
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Cursor = Cursors.Hand
        };

        grpMethod.Controls.Add(_rbCash);
        grpMethod.Controls.Add(_rbCard);

        contentPanel.Controls.AddRange(new Control[]
        {
            summaryCard,
            lblAmountTitle, _txtPayAmount, btnPayFull, btnPayHalf,
            _lblBalancePreview, grpMethod
        });

        // 3. Bottom Action Bar
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 12, 24, 12)
        };
        bottomPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottomPanel.Width, 0);
        };

        var btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(120, 38),
            Location = new Point(266, 13),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        _btnConfirm = new Button
        {
            Text = "✓ Confirm Settle",
            Size = new Size(160, 38),
            Location = new Point(396, 13),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(_btnConfirm);
        _btnConfirm.Click += BtnConfirm_Click;

        bottomPanel.Controls.Add(btnCancel);
        bottomPanel.Controls.Add(_btnConfirm);

        AcceptButton = _btnConfirm;
        CancelButton = btnCancel;

        Controls.Add(contentPanel);
        Controls.Add(bottomPanel);
        Controls.Add(headerPanel);

        Shown += (s, e) =>
        {
            _txtPayAmount.Focus();
            _txtPayAmount.SelectAll();
        };

        UpdateBalancePreview();
    }

    private static Panel BuildMiniMetric(string label, string val, Color valColor)
    {
        var pnl = new Panel { Dock = DockStyle.Fill };
        var lblT = new Label { Text = label, Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 4), AutoSize = true };
        var lblV = new Label { Text = val, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), ForeColor = valColor, Location = new Point(0, 24), AutoSize = true };
        pnl.Controls.Add(lblT);
        pnl.Controls.Add(lblV);
        return pnl;
    }

    private void UpdateBalancePreview()
    {
        if (!decimal.TryParse(_txtPayAmount.Text.Trim(), out var pay) || pay <= 0)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentDanger;
            _lblBalancePreview.Text = "⚠️ Please enter a valid payment amount.";
            return;
        }

        if (pay > _outstandingBalance)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentDanger;
            _lblBalancePreview.Text = $"⚠️ Amount exceeds pending balance of {UIHelper.FormatCurrency(_outstandingBalance)}.";
        }
        else if (pay == _outstandingBalance)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentSuccess;
            _lblBalancePreview.Text = "✓ Full Settlement (Invoice will be marked as Completed)";
        }
        else
        {
            decimal remaining = _outstandingBalance - pay;
            _lblBalancePreview.ForeColor = Color.FromArgb(245, 158, 11);
            _lblBalancePreview.Text = $"● Partial Payment (Remaining Pending: {UIHelper.FormatCurrency(remaining)})";
        }
    }

    private void BtnConfirm_Click(object? sender, EventArgs e)
    {
        if (!decimal.TryParse(_txtPayAmount.Text.Trim(), out var amount) || amount <= 0)
        {
            UIHelper.ShowWarning("Please enter a valid payment amount greater than zero.");
            _txtPayAmount.Focus();
            return;
        }

        if (amount > _outstandingBalance)
        {
            UIHelper.ShowWarning($"Payment amount ({UIHelper.FormatCurrency(amount)}) cannot exceed the pending balance of {UIHelper.FormatCurrency(_outstandingBalance)}.");
            _txtPayAmount.Focus();
            return;
        }

        SettleAmount = amount;
        SelectedPaymentMethod = _rbCard.Checked ? PaymentMethod.Card : PaymentMethod.Cash;

        DialogResult = DialogResult.OK;
        Close();
    }
}
