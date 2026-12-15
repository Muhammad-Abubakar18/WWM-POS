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
        ClientSize = new Size(580, 520);
        MinimumSize = new Size(540, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // Top Header (DPI-safe TableLayoutPanel)
        var headerPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(22, 12, 22, 12)
        };
        headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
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
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 3)
        };

        var lblSubtitle = new Label
        {
            Text = _isPendingBill
                ? "Enter customer name & phone to record this pending bill under their account."
                : "Save customer to record order history & enable WhatsApp follow-up.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            MaximumSize = new Size(520, 0),
            UseMnemonic = false,
            Margin = new Padding(0)
        };

        headerPanel.Controls.Add(lblTitle, 0, 0);
        headerPanel.Controls.Add(lblSubtitle, 0, 1);

        // Content Area
        var contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(22, 14, 22, 14),
            AutoScroll = true
        };

        var formTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 5,
            Margin = new Padding(0)
        };
        formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        // Total Bill Badge
        var pnlBillCard = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14, 10, 14, 8),
            Margin = new Padding(0, 0, 0, 14),
            WrapContents = false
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
            AutoSize = true,
            Margin = new Padding(0, 4, 10, 0)
        };

        var lblBillValue = new Label
        {
            Text = UIHelper.FormatCurrency(_totalBillAmount),
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Margin = new Padding(0)
        };
        pnlBillCard.Controls.Add(lblBillTitle);
        pnlBillCard.Controls.Add(lblBillValue);

        static TableLayoutPanel MakeFieldGroup(string labelText, Control inputCtrl, Color labelColor, Font labelFont, int bottomMargin = 12)
        {
            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 0, 0, bottomMargin)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tbl.Controls.Add(new Label
            {
                Text = labelText,
                ForeColor = labelColor,
                Font = labelFont,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 4)
            }, 0, 0);
            inputCtrl.Dock = DockStyle.Top;
            inputCtrl.Margin = new Padding(0);
            tbl.Controls.Add(inputCtrl, 0, 1);
            return tbl;
        }

        // Customer Name
        _txtName = new TextBox { Font = AppTheme.FontBody, Text = _initialName ?? "" };
        var pnlName = AppTheme.WrapInputPanel(_txtName, _isPendingBill ? "e.g. Ahmed Khan" : "e.g. Ahmed Khan (Leave blank for Walk-in)");

        // Phone Number
        _txtPhone = new TextBox { Font = AppTheme.FontBody, Text = _initialPhone ?? "" };
        var pnlPhone = AppTheme.WrapInputPanel(_txtPhone, "e.g. 0300-1234567");

        // Email (Optional)
        _txtEmail = new TextBox { Font = AppTheme.FontBody, Text = _initialEmail ?? "" };
        var pnlEmail = AppTheme.WrapInputPanel(_txtEmail, "e.g. customer@gmail.com");

        // Address (Optional)
        _txtAddress = new TextBox { Font = AppTheme.FontBody, Text = _initialAddress ?? "" };
        var pnlAddress = AppTheme.WrapInputPanel(_txtAddress, "e.g. Peshawar, Pakistan");

        formTable.Controls.Add(pnlBillCard, 0, 0);
        formTable.Controls.Add(MakeFieldGroup(_isPendingBill ? "Customer Name *" : "Customer Name (Optional)", pnlName, AppTheme.TextPrimary, AppTheme.FontBodyBold), 0, 1);
        formTable.Controls.Add(MakeFieldGroup(_isPendingBill ? "WhatsApp / Phone Number *" : "WhatsApp / Phone Number (Optional)", pnlPhone, AppTheme.TextPrimary, AppTheme.FontBodyBold), 0, 2);
        formTable.Controls.Add(MakeFieldGroup("Email Address (Optional)", pnlEmail, AppTheme.TextSecondary, AppTheme.FontSmall), 0, 3);
        formTable.Controls.Add(MakeFieldGroup("Address / City (Optional)", pnlAddress, AppTheme.TextSecondary, AppTheme.FontSmall, 4), 0, 4);

        contentPanel.Controls.Add(formTable);

        // Bottom Action Bar (DPI-safe TableLayoutPanel)
        var bottomPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 66,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(22, 13, 22, 13)
        };
        bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        bottomPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottomPanel.Width, 0);
        };

        var btnCancel = new Button
        {
            Text = "Cancel",
            AutoSize = true,
            MinimumSize = new Size(92, 40),
            Height = 40,
            Padding = new Padding(12, 0, 12, 0),
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var rightActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var btnSkip = new Button
        {
            Text = "⚡ Skip (Walk-in)",
            AutoSize = true,
            MinimumSize = new Size(145, 40),
            Height = 40,
            Padding = new Padding(12, 0, 12, 0),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0),
            UseMnemonic = false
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
            AutoSize = true,
            MinimumSize = new Size(155, 40),
            Height = 40,
            Padding = new Padding(14, 0, 14, 0),
            Cursor = Cursors.Hand,
            Margin = new Padding(0),
            UseMnemonic = false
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

        rightActions.Controls.Add(btnSave);
        rightActions.Controls.Add(btnSkip);

        bottomPanel.Controls.Add(btnCancel, 0, 0);
        bottomPanel.Controls.Add(rightActions, 1, 0);

        AcceptButton = btnSave;
        CancelButton = btnCancel;

        Controls.Add(contentPanel);
        Controls.Add(bottomPanel);
        Controls.Add(headerPanel);

        Shown += (s, e) => _txtName.Focus();
    }
}
