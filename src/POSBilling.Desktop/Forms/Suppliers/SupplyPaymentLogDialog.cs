using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplyPaymentLogDialog : Form
{
    private readonly SupplyShipmentDto _shipment;
    private TextBox _txtAmount = null!;
    private ComboBox _cboMethod = null!;
    private TextBox _txtTransactionRef = null!;
    private TextBox _txtPaidBy = null!;
    private TextBox _txtNotes = null!;
    private Label _lblRemainingPreview = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public decimal AmountPaid { get; private set; }
    public string HandledBy { get; private set; } = string.Empty;
    public string Notes { get; private set; } = string.Empty;

    public SupplyPaymentLogDialog(SupplyShipmentDto shipment)
    {
        _shipment = shipment;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = $"Log Supply Payment — {_shipment.InvoiceNumber}";
        Size = new Size(520, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };

        var lblTitle = new Label
        {
            Text = "💵 Record Supply Payment",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(20, 10)
        };
        var lblSubtitle = new Label
        {
            Text = $"Shipment: {_shipment.InvoiceNumber} | Party: {_shipment.PartyName}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(20, 40)
        };
        header.Controls.AddRange(new Control[] { lblTitle, lblSubtitle });

        var content = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            BackColor = AppTheme.BackgroundDark
        };

        var pnlSummary = new Panel
        {
            Location = new Point(24, 12),
            Size = new Size(456, 56),
            BackColor = AppTheme.BackgroundCard
        };
        pnlSummary.Paint += (s, e) =>
        {
            using var p = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(p, 0, 0, pnlSummary.Width - 1, pnlSummary.Height - 1);
        };

        var lblTotalInfo = new Label
        {
            Text = $"Total: Rs. {_shipment.TotalAmount:N2}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 10),
            AutoSize = true
        };
        var lblPaidInfo = new Label
        {
            Text = $"Paid: Rs. {_shipment.PaidAmount:N2}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.AccentSuccess,
            Location = new Point(150, 10),
            AutoSize = true
        };
        var lblPendingInfo = new Label
        {
            Text = $"Balance Due: Rs. {_shipment.RemainingAmount:N2}",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.AccentDanger,
            Location = new Point(290, 10),
            AutoSize = true
        };
        pnlSummary.Controls.AddRange(new Control[] { lblTotalInfo, lblPaidInfo, lblPendingInfo });

        int y = 80;

        var lblAmount = new Label { Text = "Payment Amount (Rs.) *:", Location = new Point(24, y), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _txtAmount = new TextBox
        {
            Location = new Point(24, y + 20),
            Size = new Size(456, 30),
            Text = _shipment.RemainingAmount > 0 ? _shipment.RemainingAmount.ToString("0.##") : "0",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.AccentSuccess,
            BorderStyle = BorderStyle.FixedSingle
        };
        _txtAmount.TextChanged += (s, e) => UpdateRemainingPreview();

        y += 60;
        var lblMethod = new Label { Text = "Payment Method *:", Location = new Point(24, y), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _cboMethod = new ComboBox
        {
            Location = new Point(24, y + 20),
            Size = new Size(220, 30),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        _cboMethod.Items.AddRange(new object[] { "Cash", "Bank Transfer", "Cheque", "Online", "Card" });
        _cboMethod.SelectedIndex = 0;

        var lblPaidBy = new Label { Text = "Paid By / Authorized Person:", Location = new Point(260, y), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _txtPaidBy = new TextBox
        {
            Location = new Point(260, y + 20),
            Size = new Size(220, 28),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        y += 60;
        var lblNotes = new Label { Text = "Notes / Remarks:", Location = new Point(24, y), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _txtNotes = new TextBox
        {
            Location = new Point(24, y + 20),
            Size = new Size(456, 50),
            Multiline = true,
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        y += 78;
        _lblRemainingPreview = new Label
        {
            Text = $"New Balance After Payment: Rs. 0.00",
            Location = new Point(24, y),
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary
        };

        y += 35;
        _btnSave = new Button
        {
            Text = "✓ Confirm Payment",
            Location = new Point(24, y),
            Size = new Size(260, 42),
            BackColor = AppTheme.AccentSuccess,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Cursor = Cursors.Hand
        };
        _btnSave.FlatAppearance.BorderSize = 0;
        _btnSave.Click += BtnSave_Click;

        _btnCancel = new Button
        {
            Text = "Cancel",
            Location = new Point(300, y),
            Size = new Size(180, 42),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextSecondary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Cursor = Cursors.Hand
        };
        _btnCancel.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        content.Controls.AddRange(new Control[]
        {
            pnlSummary,
            lblAmount, _txtAmount,
            lblMethod, _cboMethod,
            lblPaidBy, _txtPaidBy,
            lblNotes, _txtNotes,
            _lblRemainingPreview,
            _btnSave, _btnCancel
        });

        Controls.Add(content);
        Controls.Add(header);

        UpdateRemainingPreview();
    }

    private void UpdateRemainingPreview()
    {
        decimal.TryParse(_txtAmount.Text, out decimal payAmt);
        decimal newRemaining = Math.Max(0, _shipment.RemainingAmount - payAmt);
        _lblRemainingPreview.Text = $"New Balance After Payment: Rs. {newRemaining:N2}";
        if (payAmt > _shipment.RemainingAmount && _shipment.RemainingAmount > 0)
        {
            _lblRemainingPreview.Text += $" (Overpayment by Rs. {(payAmt - _shipment.RemainingAmount):N2})";
            _lblRemainingPreview.ForeColor = AppTheme.AccentWarning;
        }
        else
        {
            _lblRemainingPreview.ForeColor = AppTheme.AccentPrimary;
        }
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        if (!decimal.TryParse(_txtAmount.Text, out decimal amt) || amt <= 0)
        {
            UIHelper.ShowWarning("Please enter a valid payment amount greater than zero.");
            _txtAmount.Focus();
            return;
        }

        AmountPaid = amt;
        HandledBy = _txtPaidBy.Text.Trim();
        string transRef = _txtTransactionRef.Text.Trim();
        string refPrefix = string.IsNullOrWhiteSpace(transRef) ? "" : $" (Ref: {transRef})";
        Notes = $"[{_cboMethod.SelectedItem}{refPrefix}] {_txtNotes.Text.Trim()}".Trim();

        DialogResult = DialogResult.OK;
        Close();
    }
}
