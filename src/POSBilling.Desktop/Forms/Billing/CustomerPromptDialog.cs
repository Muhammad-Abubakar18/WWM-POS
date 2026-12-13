using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public sealed class CustomerPromptDialog : Form
{
    public string? CustomerName { get; private set; }
    public string? CustomerPhone { get; private set; }
    public string? CustomerEmail { get; private set; }
    public string? CustomerAddress { get; private set; }
    public bool IsSkipped { get; private set; } = false;

    private readonly decimal _totalBillAmount;
    private readonly string? _initialName;
    private readonly string? _initialPhone;
    private readonly string? _initialEmail;
    private readonly string? _initialAddress;
    private readonly bool _isPendingBill;

    private TextBox _txtName = null!;
    private TextBox _txtPhone = null!;
    private TextBox _txtEmail = null!;
    private TextBox _txtAddress = null!;

    public CustomerPromptDialog(
        decimal totalBillAmount,
        string? initialName = null,
        string? initialPhone = null,
        string? initialEmail = null,
        string? initialAddress = null,
        bool isPendingBill = false)
    {
        _totalBillAmount = totalBillAmount;
        _initialName = initialName;
        _initialPhone = initialPhone;
        _initialEmail = initialEmail;
        _initialAddress = initialAddress;
        _isPendingBill = isPendingBill;

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = _isPendingBill ? "Pending Bill — Customer Information" : "Customer Information (Optional)";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(520, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // Top Header
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(22, 10, 22, 10)
        };
        headerPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = _isPendingBill ? "👤 Pending Bill — Customer Details" : "👤 Customer Information (Optional)",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = _isPendingBill ? AppTheme.AccentWarning : AppTheme.TextPrimary,
            Location = new Point(20, 10),
            AutoSize = true
        };

        var lblSubtitle = new Label
        {
            Text = _isPendingBill
                ? "Enter customer name & phone to record this pending bill under their account."
                : "Save customer to record order history & enable WhatsApp follow-up.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(22, 40),
            AutoSize = true
        };

        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        // Content Area
        var contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(22, 14, 22, 14)
        };

        // Total Bill Badge
        var pnlBillCard = new Panel
        {
            Location = new Point(22, 82),
            Size = new Size(476, 44),
            BackColor = AppTheme.BackgroundCard
        };
        pnlBillCard.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(AppTheme.AccentPrimary);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, pnlBillCard.Height);
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlBillCard.Width - 1, pnlBillCard.Height - 1);
        };

        var lblBillTitle = new Label
        {
            Text = "ORDER TOTAL BILL:",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 14),
            AutoSize = true
        };

        var lblBillValue = new Label
        {
            Text = UIHelper.FormatCurrency(_totalBillAmount),
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(140, 10),
            AutoSize = true
        };
        pnlBillCard.Controls.Add(lblBillTitle);
        pnlBillCard.Controls.Add(lblBillValue);

        int y = 138;

        // Customer Name
        var lblName = new Label
        {
            Text = _isPendingBill ? "Customer Name *" : "Customer Name (Optional)",
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            Location = new Point(22, y)
        };
        _txtName = new TextBox { Width = 476, Font = AppTheme.FontBody, Text = _initialName ?? "" };
        var pnlName = AppTheme.WrapInputPanel(_txtName, _isPendingBill ? "e.g. Ahmed Khan" : "e.g. Ahmed Khan (Leave blank for Walk-in)");
        pnlName.Location = new Point(22, y + 20);
        pnlName.Width = 476;

        y += 66;

        // Phone Number
        var lblPhone = new Label
        {
            Text = _isPendingBill ? "WhatsApp / Phone Number *" : "WhatsApp / Phone Number (Optional)",
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            AutoSize = true,
            Location = new Point(22, y)
        };
        _txtPhone = new TextBox { Width = 476, Font = AppTheme.FontBody, Text = _initialPhone ?? "" };
        var pnlPhone = AppTheme.WrapInputPanel(_txtPhone, "e.g. 0300-1234567");
        pnlPhone.Location = new Point(22, y + 20);
        pnlPhone.Width = 476;

        y += 66;

        // Email (Optional)
        var lblEmail = new Label { Text = "Email Address (Optional)", ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall, AutoSize = true, Location = new Point(22, y) };
        _txtEmail = new TextBox { Width = 476, Font = AppTheme.FontBody, Text = _initialEmail ?? "" };
        var pnlEmail = AppTheme.WrapInputPanel(_txtEmail, "e.g. customer@gmail.com");
        pnlEmail.Location = new Point(22, y + 18);
        pnlEmail.Width = 476;

        y += 64;

        // Address (Optional)
        var lblAddress = new Label { Text = "Address / City (Optional)", ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall, AutoSize = true, Location = new Point(22, y) };
        _txtAddress = new TextBox { Width = 476, Font = AppTheme.FontBody, Text = _initialAddress ?? "" };
        var pnlAddress = AppTheme.WrapInputPanel(_txtAddress, "e.g. Peshawar, Pakistan");
        pnlAddress.Location = new Point(22, y + 18);
        pnlAddress.Width = 476;

        contentPanel.Controls.AddRange(new Control[]
        {
            pnlBillCard,
            lblName, pnlName,
            lblPhone, pnlPhone,
            lblEmail, pnlEmail,
            lblAddress, pnlAddress
        });

        // Bottom Action Bar
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(22, 12, 22, 12)
        };
        bottomPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottomPanel.Width, 0);
        };

        var btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(90, 40),
            Location = new Point(22, 12),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var btnSkip = new Button
        {
            Text = "⚡ Skip (Walk-in)",
            Size = new Size(150, 40),
            Location = new Point(175, 12),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnSkip);
        btnSkip.Click += (s, e) =>
        {
            IsSkipped = true;
            CustomerName = null;
            CustomerPhone = null;
            CustomerEmail = null;
            CustomerAddress = null;
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnSave = new Button
        {
            Text = "✔ Save & Complete",
            Size = new Size(160, 40),
            Location = new Point(338, 12),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(btnSave);
        btnSave.Click += (s, e) =>
        {
            var rawName = _txtName.Text.Trim();
            var rawPhone = _txtPhone.Text.Trim();
            var rawEmail = _txtEmail.Text.Trim();
            var rawAddress = _txtAddress.Text.Trim();

            // If everything is blank, treat as skip
            if (string.IsNullOrWhiteSpace(rawName) && string.IsNullOrWhiteSpace(rawPhone) &&
                string.IsNullOrWhiteSpace(rawEmail) && string.IsNullOrWhiteSpace(rawAddress))
            {
                IsSkipped = true;
                CustomerName = null;
                CustomerPhone = null;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            IsSkipped = false;
            CustomerName = string.IsNullOrWhiteSpace(rawName) ? "Walk-in Customer" : rawName;
            CustomerPhone = string.IsNullOrWhiteSpace(rawPhone) ? null : rawPhone;
            CustomerEmail = string.IsNullOrWhiteSpace(rawEmail) ? null : rawEmail;
            CustomerAddress = string.IsNullOrWhiteSpace(rawAddress) ? null : rawAddress;

            DialogResult = DialogResult.OK;
            Close();
        };

        bottomPanel.Controls.Add(btnCancel);
        bottomPanel.Controls.Add(btnSkip);
        bottomPanel.Controls.Add(btnSave);

        AcceptButton = btnSave;
        CancelButton = btnCancel;

        Controls.Add(contentPanel);
        Controls.Add(bottomPanel);
        Controls.Add(headerPanel);

        Shown += (s, e) => _txtName.Focus();
    }
}
