using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Customers;

public sealed class CustomerWhatsAppDialog : Form
{
    private readonly string _customerName;
    private readonly string _phone;
    private TextBox _txtPhone = null!;
    private TextBox _txtMessage = null!;
    private ComboBox _cmbTemplates = null!;

    public CustomerWhatsAppDialog(string customerName, string phone)
    {
        _customerName = string.IsNullOrWhiteSpace(customerName) ? "Valued Customer" : customerName;
        _phone = phone ?? string.Empty;

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "WhatsApp Customer";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(560, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // Header Panel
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
            Text = "💬 Send WhatsApp Message",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(16, 185, 129), // Emerald WhatsApp green
            Location = new Point(20, 10),
            AutoSize = true
        };

        var lblSubtitle = new Label
        {
            Text = $"Send order greetings, balance alerts, or promotions to '{_customerName}'.",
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

        int y = 84;

        // Recipient Phone
        var lblPhoneTag = new Label
        {
            Text = "Recipient WhatsApp Number *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(22, y),
            AutoSize = true
        };
        _txtPhone = new TextBox { Text = _phone, Width = 516, Font = AppTheme.FontBody };
        var pnlPhone = AppTheme.WrapInputPanel(_txtPhone, "e.g. 03001234567");
        pnlPhone.Location = new Point(22, y + 20);
        pnlPhone.Width = 516;

        y += 72;

        // Message Templates Dropdown
        var lblTplTag = new Label
        {
            Text = "Quick Message Template (Select to Auto-Fill)",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(22, y),
            AutoSize = true
        };

        _cmbTemplates = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(22, y + 22),
            Width = 516,
            Font = AppTheme.FontBody
        };
        _cmbTemplates.Items.AddRange(new object[]
        {
            "✨ Thank You & Receipt Confirmation",
            "🛍️ Special Promotion & New Arrivals",
            "⏳ Pending Balance Reminder",
            "✍️ Custom Message"
        });
        _cmbTemplates.SelectedIndex = 0;
        _cmbTemplates.SelectedIndexChanged += OnTemplateChanged;

        y += 66;

        // Message Text Area
        var lblMsgTag = new Label
        {
            Text = "Message Text *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(22, y),
            AutoSize = true
        };

        _txtMessage = new TextBox
        {
            Location = new Point(22, y + 22),
            Size = new Size(516, 120),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 10f),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        contentPanel.Controls.AddRange(new Control[]
        {
            lblPhoneTag, pnlPhone,
            lblTplTag, _cmbTemplates,
            lblMsgTag, _txtMessage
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
            Size = new Size(100, 40),
            Location = new Point(22, 12),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => Close();

        var btnSend = new Button
        {
            Text = "🚀 Open in WhatsApp",
            Size = new Size(190, 40),
            Location = new Point(348, 12),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleCustomColorButton(btnSend, Color.FromArgb(16, 185, 129));
        btnSend.Click += (s, e) =>
        {
            var targetPhone = _txtPhone.Text.Trim();
            var targetMsg = _txtMessage.Text.Trim();

            if (string.IsNullOrWhiteSpace(targetPhone))
            {
                UIHelper.ShowWarning("Please enter a valid recipient phone number.");
                _txtPhone.Focus();
                return;
            }

            if (WhatsAppHelper.OpenChat(targetPhone, targetMsg))
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        };

        bottomPanel.Controls.Add(btnCancel);
        bottomPanel.Controls.Add(btnSend);

        Controls.Add(contentPanel);
        Controls.Add(bottomPanel);
        Controls.Add(headerPanel);

        ApplyTemplate(0);
    }

    private void OnTemplateChanged(object? sender, EventArgs e)
    {
        ApplyTemplate(_cmbTemplates.SelectedIndex);
    }

    private void ApplyTemplate(int index)
    {
        switch (index)
        {
            case 0:
                _txtMessage.Text = $"Dear {_customerName},\n\nThank you for shopping at HS fitness & sports! We appreciate your business and look forward to serving you again soon.\n\nBest regards,\nHS fitness & sports";
                break;
            case 1:
                _txtMessage.Text = $"Hello {_customerName}!\n\nWe have exciting new sportswear, shoes, and gym accessories in stock at HS fitness & sports. Visit our store or reply to this message to check available items!\n\nBest regards,\nHS fitness & sports";
                break;
            case 2:
                _txtMessage.Text = $"Dear {_customerName},\n\nThis is a friendly reminder regarding your pending balance at HS fitness & sports. Kindly visit our store to settle your invoice at your earliest convenience.\n\nThank you!";
                break;
            case 3:
                _txtMessage.Text = $"Dear {_customerName},\n\n";
                break;
        }
    }
}
