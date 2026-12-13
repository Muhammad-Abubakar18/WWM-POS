using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public class CustomerInfoForm : Form
{
    public string CustomerName { get; private set; } = string.Empty;
    public string CustomerPhone { get; private set; } = string.Empty;
    public decimal InitialPaidAmount { get; private set; } = 0m;

    private readonly decimal _totalBillAmount;
    private TextBox _txtName = null!;
    private TextBox _txtPhone = null!;
    private TextBox _txtInitialPaid = null!;
    private Label _lblBalancePreview = null!;

    public CustomerInfoForm(decimal totalBillAmount = 0m)
    {
        _totalBillAmount = Math.Max(0m, totalBillAmount);
        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "Pay Later — Customer Information & Advance Payment";
        Size = new Size(560, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundPanel;
        Font = AppTheme.FontBody;

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 20, 24, 20),
            RowCount = 6,
            ColumnCount = 1,
            AutoScroll = true
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Header + Total Card
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Name
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Phone
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Initial Payment
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Balance Preview
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Buttons

        // 1. Header & Summary Card
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12)
        };

        var lblHeader = new Label
        {
            Text = "📋  Customer Details (Pay Later / Pending Bill)",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(0, 0)
        };
        pnlHeader.Controls.Add(lblHeader);

        if (_totalBillAmount > 0)
        {
            var pnlBillCard = new Panel
            {
                Location = new Point(0, 28),
                Size = new Size(495, 48),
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
                Text = "TOTAL ORDER BILL:",
                Font = AppTheme.FontSmall,
                ForeColor = AppTheme.TextSecondary,
                Location = new Point(12, 14),
                AutoSize = true
            };

            var lblBillValue = new Label
            {
                Text = UIHelper.FormatCurrency(_totalBillAmount),
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = AppTheme.AccentPrimary,
                Location = new Point(145, 12),
                AutoSize = true
            };

            pnlBillCard.Controls.Add(lblBillTitle);
            pnlBillCard.Controls.Add(lblBillValue);
            pnlHeader.Controls.Add(pnlBillCard);
            pnlHeader.Height = 82;
        }

        // 2. Customer Name (Required)
        var pnlNameBox = new Panel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        var lblNameTag = new Label
        {
            Text = "Customer Name (Required) *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 0),
            AutoSize = true
        };

        _txtName = new TextBox { Width = 495, Font = AppTheme.FontBody };
        var pnlNameInput = AppTheme.WrapInputPanel(_txtName, "Enter Customer Name");
        pnlNameInput.Location = new Point(0, 22);
        pnlNameInput.Width = 495;

        pnlNameBox.Controls.Add(lblNameTag);
        pnlNameBox.Controls.Add(pnlNameInput);

        // 3. Contact / Phone (Optional)
        var pnlPhoneBox = new Panel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        var lblPhoneTag = new Label
        {
            Text = "Contact / Phone Number (Optional):",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 0),
            AutoSize = true
        };

        _txtPhone = new TextBox { Width = 495, Font = AppTheme.FontBody };
        var pnlPhoneInput = AppTheme.WrapInputPanel(_txtPhone, "e.g. 0300-1234567");
        pnlPhoneInput.Location = new Point(0, 22);
        pnlPhoneInput.Width = 495;

        pnlPhoneBox.Controls.Add(lblPhoneTag);
        pnlPhoneBox.Controls.Add(pnlPhoneInput);

        // 4. Initial / Advance Paid Amount (Optional)
        var pnlInitialPaidBox = new Panel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        var lblPaidTag = new Label
        {
            Text = "Initial / Advance Paid Amount (Optional — PKR):",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 0),
            AutoSize = true
        };

        var pnlPaidRow = new Panel { Location = new Point(0, 22), Size = new Size(495, 38) };

        _txtInitialPaid = new TextBox
        {
            Location = new Point(0, 2),
            Width = 220,
            Height = 32,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Text = "0",
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.AccentSuccess
        };
        _txtInitialPaid.TextChanged += (s, e) => UpdateBalancePreview();

        var btnZero = new Button
        {
            Text = "₨ 0 (None)",
            Location = new Point(228, 1),
            Width = 84,
            Height = 33,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnZero);
        btnZero.Click += (s, e) => _txtInitialPaid.Text = "0";

        var btnHalf = new Button
        {
            Text = "50%",
            Location = new Point(318, 1),
            Width = 78,
            Height = 33,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnHalf);
        btnHalf.Click += (s, e) => _txtInitialPaid.Text = (_totalBillAmount / 2m).ToString("0.##");

        var btnFull = new Button
        {
            Text = "100% Full",
            Location = new Point(402, 1),
            Width = 92,
            Height = 33,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnFull);
        btnFull.Click += (s, e) => _txtInitialPaid.Text = _totalBillAmount.ToString("0.##");

        pnlPaidRow.Controls.Add(_txtInitialPaid);
        pnlPaidRow.Controls.Add(btnZero);
        pnlPaidRow.Controls.Add(btnHalf);
        pnlPaidRow.Controls.Add(btnFull);

        pnlInitialPaidBox.Controls.Add(lblPaidTag);
        pnlInitialPaidBox.Controls.Add(pnlPaidRow);

        // 5. Live Balance Preview Label
        _lblBalancePreview = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.AccentWarning,
            Text = _totalBillAmount > 0
                ? $"⏳ Full Amount ({UIHelper.FormatCurrency(_totalBillAmount)}) will be recorded as Pending Due."
                : "⏳ Invoice will be recorded as Pending Bill.",
            Margin = new Padding(0, 0, 0, 14)
        };

        // 6. Action Buttons
        var pnlButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 0)
        };

        var btnConfirm = new Button { Text = "✔  Confirm & Proceed", Width = 180, Height = 42 };
        AppTheme.StylePrimaryButton(btnConfirm);
        btnConfirm.Click += BtnConfirm_Click;

        var btnCancel = new Button { Text = "Cancel", Width = 100, Height = 42, Margin = new Padding(0, 0, 10, 0) };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        pnlButtons.Controls.Add(btnConfirm);
        pnlButtons.Controls.Add(btnCancel);

        mainLayout.Controls.Add(pnlHeader, 0, 0);
        mainLayout.Controls.Add(pnlNameBox, 0, 1);
        mainLayout.Controls.Add(pnlPhoneBox, 0, 2);
        mainLayout.Controls.Add(pnlInitialPaidBox, 0, 3);
        mainLayout.Controls.Add(_lblBalancePreview, 0, 4);
        mainLayout.Controls.Add(pnlButtons, 0, 5);

        Controls.Add(mainLayout);
        UpdateBalancePreview();
    }

    private void UpdateBalancePreview()
    {
        var raw = _txtInitialPaid.Text.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            raw = "0";
        }

        if (!decimal.TryParse(raw, out decimal paid) || paid < 0)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentDanger;
            _lblBalancePreview.Text = "⚠️ Please enter a valid initial payment amount (or 0).";
            return;
        }

        if (_totalBillAmount <= 0)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentWarning;
            _lblBalancePreview.Text = paid > 0
                ? $"● Initial Paid: {UIHelper.FormatCurrency(paid)}"
                : "⏳ Invoice will be recorded as Pending Bill.";
            return;
        }

        if (paid > _totalBillAmount)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentDanger;
            _lblBalancePreview.Text = $"⚠️ Initial payment ({UIHelper.FormatCurrency(paid)}) cannot exceed total bill ({UIHelper.FormatCurrency(_totalBillAmount)}).";
        }
        else if (paid == 0)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentWarning;
            _lblBalancePreview.Text = $"⏳ Full Amount ({UIHelper.FormatCurrency(_totalBillAmount)}) will be recorded as Pending Due.";
        }
        else if (paid == _totalBillAmount)
        {
            _lblBalancePreview.ForeColor = AppTheme.AccentSuccess;
            _lblBalancePreview.Text = $"✓ Full Amount Paid ({UIHelper.FormatCurrency(paid)}) — Invoice will be marked as Completed.";
        }
        else
        {
            decimal remaining = _totalBillAmount - paid;
            _lblBalancePreview.ForeColor = Color.FromArgb(20, 184, 166); // Teal
            _lblBalancePreview.Text = $"● Initial Paid: {UIHelper.FormatCurrency(paid)} | Remaining Pending Due: {UIHelper.FormatCurrency(remaining)}";
        }
    }

    private void BtnConfirm_Click(object? sender, EventArgs e)
    {
        var name = _txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || name == "Enter Customer Name")
        {
            UIHelper.ShowWarning("Please enter customer name for Pay Later order.");
            _txtName.Focus();
            return;
        }

        var rawPaid = _txtInitialPaid.Text.Trim();
        if (string.IsNullOrEmpty(rawPaid))
        {
            rawPaid = "0";
        }

        if (!decimal.TryParse(rawPaid, out decimal paid) || paid < 0)
        {
            UIHelper.ShowWarning("Please enter a valid initial payment amount (or 0).");
            _txtInitialPaid.Focus();
            return;
        }

        if (_totalBillAmount > 0 && paid > _totalBillAmount)
        {
            UIHelper.ShowWarning($"Initial payment ({UIHelper.FormatCurrency(paid)}) cannot exceed total bill ({UIHelper.FormatCurrency(_totalBillAmount)}).");
            _txtInitialPaid.Focus();
            return;
        }

        CustomerName = name;
        CustomerPhone = (_txtPhone.Text.Trim() == "e.g. 0300-1234567" || string.IsNullOrWhiteSpace(_txtPhone.Text)) ? "" : _txtPhone.Text.Trim();
        InitialPaidAmount = paid;

        DialogResult = DialogResult.OK;
        Close();
    }
}
