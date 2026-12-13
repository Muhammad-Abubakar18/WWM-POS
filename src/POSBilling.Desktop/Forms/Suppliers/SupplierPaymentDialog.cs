using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplierPaymentDialog : Form
{
    private readonly string _supplierName;
    private readonly decimal _totalAmount;
    private readonly decimal _totalPaid;
    private readonly decimal _currentPending;

    private TextBox _txtAmount = null!;
    private TextBox _txtReceivedBy = null!;
    private Label _lblRemainingPreview = null!;
    private Button _btnConfirm = null!;
    private Button _btnCancel = null!;

    public decimal AmountToPay { get; private set; }
    public string ReceivedBy { get; private set; } = string.Empty;

    public SupplierPaymentDialog(string supplierName, decimal totalAmount, decimal totalPaid, decimal currentPending)
    {
        _supplierName = supplierName;
        _totalAmount = totalAmount;
        _totalPaid = totalPaid;
        _currentPending = currentPending;

        InitializeComponent();
    }

    public SupplierPaymentDialog(string supplierName, decimal currentPending)
        : this(supplierName, currentPending, 0, currentPending)
    {
    }

    private void InitializeComponent()
    {
        Text = "HS fitness & sports — Clear / Pay Supplier Balance";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(540, 480);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };

        var lblTitle = new Label
        {
            Text = "💳 Supplier Payment Clearance",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(20, 10)
        };
        var lblSubtitle = new Label
        {
            Text = $"Disburse payment and update financial balances for '{_supplierName}'.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(20, 42)
        };
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        var contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            BackColor = AppTheme.BackgroundDark
        };

        int startY = 12;

        // Financial Summary Badges Row
        var pnlSummaryBox = new Panel
        {
            Location = new Point(24, startY),
            Size = new Size(475, 48),
            BackColor = AppTheme.BackgroundCard
        };
        pnlSummaryBox.Paint += (s, e) =>
        {
            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, pnlSummaryBox.Width - 1, pnlSummaryBox.Height - 1);
        };

        var lblTotalInfo = new Label
        {
            Text = $"Total: PKR {_totalAmount:N0}",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(12, 14),
            AutoSize = true
        };
        var lblPaidInfo = new Label
        {
            Text = $"Paid: PKR {_totalPaid:N0}",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentSuccess,
            Location = new Point(165, 14),
            AutoSize = true
        };
        var lblPendingInfo = new Label
        {
            Text = $"Remaining: PKR {_currentPending:N0}",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentDanger,
            Location = new Point(310, 14),
            AutoSize = true
        };
        pnlSummaryBox.Controls.Add(lblTotalInfo);
        pnlSummaryBox.Controls.Add(lblPaidInfo);
        pnlSummaryBox.Controls.Add(lblPendingInfo);
        contentPanel.Controls.Add(pnlSummaryBox);
        startY += 60;

        // Amount Input
        var lblAmountPrompt = new Label
        {
            Text = "Amount to Clear / Pay (PKR) *",
            Location = new Point(24, startY),
            AutoSize = true,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold
        };
        startY += 22;

        _txtAmount = new TextBox
        {
            Text = _currentPending.ToString("0.##"),
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.BackgroundCard
        };

        var pnlAmount = AppTheme.WrapInputPanel(_txtAmount, "0");
        pnlAmount.Location = new Point(24, startY);
        pnlAmount.Width = 475;
        _txtAmount.ForeColor = AppTheme.TextPrimary;
        startY += 48;

        // Remaining Preview Label
        _lblRemainingPreview = new Label
        {
            Text = "✨ Remaining Balance After Payment: PKR 0 (Fully Cleared)",
            Location = new Point(24, startY),
            AutoSize = true,
            ForeColor = AppTheme.AccentSuccess,
            Font = AppTheme.FontSmall
        };
        contentPanel.Controls.Add(_lblRemainingPreview);
        startY += 26;

        _txtAmount.TextChanged += (_, __) => UpdateRemainingPreview();

        // Received By Input
        var lblReceivedBy = new Label
        {
            Text = "Received By / Person Taking Amount (Name) *",
            Location = new Point(24, startY),
            AutoSize = true,
            ForeColor = AppTheme.TextPrimary
        };
        startY += 22;

        _txtReceivedBy = new TextBox();
        var pnlReceivedBy = AppTheme.WrapInputPanel(_txtReceivedBy, "e.g. Aslam / Representative Name");
        pnlReceivedBy.Location = new Point(24, startY);
        pnlReceivedBy.Width = 475;

        contentPanel.Controls.Add(lblAmountPrompt);
        contentPanel.Controls.Add(pnlAmount);
        contentPanel.Controls.Add(lblReceivedBy);
        contentPanel.Controls.Add(pnlReceivedBy);

        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BackColor = AppTheme.BackgroundPanel
        };

        _btnConfirm = new Button
        {
            Text = "💳 Confirm Payment",
            Width = 180,
            Height = 40,
            Location = new Point(320, 12)
        };
        AppTheme.StylePrimaryButton(_btnConfirm);
        _btnConfirm.Click += BtnConfirm_Click;

        _btnCancel = new Button
        {
            Text = "Cancel",
            Width = 100,
            Height = 40,
            Location = new Point(210, 12)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => { DialogResult = DialogResult.Cancel; Close(); };

        bottomPanel.Controls.Add(_btnConfirm);
        bottomPanel.Controls.Add(_btnCancel);

        Controls.Add(contentPanel);
        Controls.Add(bottomPanel);
        Controls.Add(headerPanel);

        UpdateRemainingPreview();
    }

    private void UpdateRemainingPreview()
    {
        if (decimal.TryParse(_txtAmount.Text.Trim(), out decimal val) && val >= 0)
        {
            decimal remaining = Math.Max(0, _currentPending - val);
            if (remaining == 0)
            {
                _lblRemainingPreview.Text = "✨ Remaining Balance After Payment: PKR 0 (Fully Cleared)";
                _lblRemainingPreview.ForeColor = AppTheme.AccentSuccess;
            }
            else
            {
                _lblRemainingPreview.Text = $"⏳ Remaining Balance After Payment: PKR {remaining:N0} (Partially Cleared)";
                _lblRemainingPreview.ForeColor = AppTheme.AccentWarning;
            }
        }
        else
        {
            _lblRemainingPreview.Text = $"⏳ Current Pending Balance: PKR {_currentPending:N0}";
            _lblRemainingPreview.ForeColor = AppTheme.TextMuted;
        }
    }

    private void BtnConfirm_Click(object? sender, EventArgs e)
    {
        string textAmount = _txtAmount.Text.Trim();
        if (!decimal.TryParse(textAmount, out decimal val) || val <= 0)
        {
            UIHelper.ShowWarning("Please enter a valid positive payment amount.");
            _txtAmount.Focus();
            return;
        }

        if (val > _currentPending)
        {
            UIHelper.ShowWarning($"Payment amount cannot exceed current pending balance of PKR {_currentPending:N0}.");
            _txtAmount.Focus();
            return;
        }

        string receivedBy = _txtReceivedBy.Text.Trim();
        if (string.IsNullOrWhiteSpace(receivedBy) || receivedBy == "e.g. Aslam / Representative Name")
        {
            UIHelper.ShowWarning("Please enter the name of the person taking / receiving the amount.");
            _txtReceivedBy.Focus();
            return;
        }

        AmountToPay = val;
        ReceivedBy = receivedBy;

        DialogResult = DialogResult.OK;
        Close();
    }
}
