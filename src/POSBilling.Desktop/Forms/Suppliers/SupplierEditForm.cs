using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplierEditForm : Form
{
    private readonly SupplierDto? _existingSupplier;

    private TextBox _txtName = null!;
    private TextBox _txtSupplierOf = null!;
    private TextBox _txtPhone = null!;
    private TextBox _txtAddress = null!;
    private TextBox _txtTotalAmount = null!;
    private TextBox _txtTotalPaid = null!;
    private TextBox _txtTotalPending = null!;
    private DateTimePicker _dtpDueDate = null!;
    private NumericUpDown _numAlertDays = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;
    private bool _isCalculating = false;

    public SupplierDto SupplierDto { get; private set; } = new();

    public SupplierEditForm(SupplierDto? existingSupplier = null)
    {
        _existingSupplier = existingSupplier;
        InitializeComponent();
        
        if (_existingSupplier != null)
        {
            LoadSupplierData();
        }
    }

    private void InitializeComponent()
    {
        Text = _existingSupplier == null ? "HS fitness & sports — Add Supplier" : "HS fitness & sports — Edit Supplier";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(680, 780);
        MinimumSize = new Size(640, 720);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // ═════════════════════════════════════════════════════════════
        // ── 1. Top Header Card ───────────────────────────────────────
        // ═════════════════════════════════════════════════════════════
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 75,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 14, 24, 14)
        };
        headerPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = _existingSupplier == null ? "🚚 Add New Supplier" : "🚚 Edit Supplier Details",
            UseMnemonic = false,
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 12),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Configure supplier profile, contact info, total purchase amount, and due date.",
            UseMnemonic = false,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(24, 42),
            AutoSize = true
        };
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        // ═════════════════════════════════════════════════════════════
        // ── 2. Bottom Action Footer Bar ─────────────────────────────
        // ═════════════════════════════════════════════════════════════
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 12, 24, 12)
        };
        bottomPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottomPanel.Width, 0);
        };

        var pnlButtons = new TableLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 320,
            Height = 44,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        pnlButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F)); // Cancel
        pnlButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F)); // Add / Save

        _btnCancel = new Button
        {
            Text = "Cancel",
            Dock = DockStyle.Fill,
            Height = 40,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => { DialogResult = DialogResult.Cancel; Close(); };

        _btnSave = new Button
        {
            Text = _existingSupplier == null ? "✔ Add Supplier" : "💾 Save Supplier",
            Dock = DockStyle.Fill,
            Height = 40,
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += BtnSave_Click;

        pnlButtons.Controls.Add(_btnCancel, 0, 0);
        pnlButtons.Controls.Add(_btnSave, 1, 0);
        bottomPanel.Controls.Add(pnlButtons);

        // ═════════════════════════════════════════════════════════════
        // ── 3. Main Form Content Area ───────────────────────────────
        // ═════════════════════════════════════════════════════════════
        var contentScroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(24, 16, 24, 16)
        };

        var mainTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 2,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        mainTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // ─────────────────────────────────────────────────────────────
        // ── Card 1: 📋 General & Contact Information ─────────────────
        // ─────────────────────────────────────────────────────────────
        var cardInfo = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(18, 14, 18, 16),
            Margin = new Padding(0, 0, 0, 16)
        };
        cardInfo.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, cardInfo.Width - 1, cardInfo.Height - 1);
        };

        var tableInfo = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        tableInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tableInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tableInfo.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F)); // Section Header
        tableInfo.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F)); // Name (Span 2)
        tableInfo.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F)); // Supplier Of (Span 2)
        tableInfo.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F)); // Phone & Address

        var lblSec1 = new Label
        {
            Text = "📋 1. General & Contact Information",
            UseMnemonic = false,
            Font = AppTheme.FontHeading,
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 0, 4)
        };
        tableInfo.Controls.Add(lblSec1, 0, 0);
        tableInfo.SetColumnSpan(lblSec1, 2);

        // Row 1: Supplier Name *
        var pnlName = CreateField("Supplier Name *:", out _txtName, "e.g. Sialkot Sports Goods Co.", isRequired: true);
        tableInfo.Controls.Add(pnlName, 0, 1);
        tableInfo.SetColumnSpan(pnlName, 2);

        // Row 2: Supplier Of
        var pnlSupplierOf = CreateField("Supplier Of (Categories/Items Supplied):", out _txtSupplierOf, "e.g. Cricket Bats, Football Kits, Dumbbells, Olympic Rods");
        tableInfo.Controls.Add(pnlSupplierOf, 0, 2);
        tableInfo.SetColumnSpan(pnlSupplierOf, 2);

        // Row 3: Phone & Address
        var pnlPhone = CreateField("Contact / Phone Number:", out _txtPhone, "e.g. 0300-1234567");
        pnlPhone.Margin = new Padding(0, 0, 10, 0);
        tableInfo.Controls.Add(pnlPhone, 0, 3);

        var pnlAddress = CreateField("City / Address Location:", out _txtAddress, "e.g. Shop #4, Sports Market, Lahore");
        pnlAddress.Margin = new Padding(10, 0, 0, 0);
        tableInfo.Controls.Add(pnlAddress, 1, 3);

        cardInfo.Controls.Add(tableInfo);

        // ─────────────────────────────────────────────────────────────
        // ── Card 2: 💰 Financial Ledger & Due Date Schedule ──────────
        // ─────────────────────────────────────────────────────────────
        var cardFinance = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(18, 14, 18, 16),
            Margin = new Padding(0, 0, 0, 12)
        };
        cardFinance.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, cardFinance.Width - 1, cardFinance.Height - 1);
        };

        var tableFinance = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        tableFinance.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tableFinance.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tableFinance.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F)); // Section Header
        tableFinance.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F)); // Total Amount & Total Paid
        tableFinance.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F)); // Remaining Amount & Due Date
        tableFinance.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F)); // Alert Days & Formula Note

        var lblSec2 = new Label
        {
            Text = "💰 2. Financial Ledger & Due Date Schedule",
            UseMnemonic = false,
            Font = AppTheme.FontHeading,
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 0, 4)
        };
        tableFinance.Controls.Add(lblSec2, 0, 0);
        tableFinance.SetColumnSpan(lblSec2, 2);

        // Row 1: Total Amount & Total Paid
        var pnlTotal = CreateField("Total Business Amount (PKR):", out _txtTotalAmount, "0", isNumeric: true, foreColor: AppTheme.TextPrimary);
        pnlTotal.Margin = new Padding(0, 0, 10, 0);
        _txtTotalAmount.Text = "0";
        tableFinance.Controls.Add(pnlTotal, 0, 1);

        var pnlPaid = CreateField("Total Paid Amount (PKR):", out _txtTotalPaid, "0", isNumeric: true, foreColor: AppTheme.AccentSuccess);
        pnlPaid.Margin = new Padding(10, 0, 0, 0);
        _txtTotalPaid.Text = "0";
        tableFinance.Controls.Add(pnlPaid, 1, 1);

        // Row 2: Remaining Balance & Due Date
        var pnlPending = CreateField("Remaining Balance (PKR):", out _txtTotalPending, "0", isNumeric: true, foreColor: AppTheme.AccentDanger);
        pnlPending.Margin = new Padding(0, 0, 10, 0);
        _txtTotalPending.Text = "0";
        tableFinance.Controls.Add(pnlPending, 0, 2);

        var pnlDueDate = new Panel { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 0) };
        var lblDueDate = new Label { Text = "Payment Due Date:", UseMnemonic = false, Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextPrimary, Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.BottomLeft };
        _dtpDueDate = new DateTimePicker
        {
            Dock = DockStyle.Top,
            Height = 32,
            Format = DateTimePickerFormat.Short,
            ShowCheckBox = true,
            Checked = false,
            Font = AppTheme.FontInput
        };
        pnlDueDate.Controls.Add(_dtpDueDate);
        pnlDueDate.Controls.Add(lblDueDate);
        tableFinance.Controls.Add(pnlDueDate, 1, 2);

        // Row 3: Alert Days & Formula Note
        var pnlAlert = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
        var lblAlertDays = new Label { Text = "Due Alert Threshold (Days):", UseMnemonic = false, Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextPrimary, Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.BottomLeft };
        _numAlertDays = new NumericUpDown
        {
            Dock = DockStyle.Top,
            Height = 32,
            Minimum = 1,
            Maximum = 30,
            Value = 2,
            Font = AppTheme.FontInput,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center
        };
        pnlAlert.Controls.Add(_numAlertDays);
        pnlAlert.Controls.Add(lblAlertDays);
        tableFinance.Controls.Add(pnlAlert, 0, 3);

        var pnlFormula = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(12, 6, 12, 6),
            Margin = new Padding(10, 6, 0, 4)
        };
        pnlFormula.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlFormula.Width - 1, pnlFormula.Height - 1);
        };
        var lblFormula = new Label
        {
            Text = "💡 Formula: Remaining = Total Amount − Total Paid",
            UseMnemonic = false,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.AccentWarning,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };
        pnlFormula.Controls.Add(lblFormula);
        tableFinance.Controls.Add(pnlFormula, 1, 3);

        cardFinance.Controls.Add(tableFinance);

        // Assemble Content
        mainTable.Controls.Add(cardInfo, 0, 0);
        mainTable.Controls.Add(cardFinance, 0, 1);
        contentScroll.Controls.Add(mainTable);

        // Dynamic Calculations
        _txtTotalAmount.TextChanged += (_, __) => RecalculateRemaining();
        _txtTotalPaid.TextChanged += (_, __) => RecalculateRemaining();
        _txtTotalPending.TextChanged += (_, __) => RecalculateFromRemaining();

        Controls.Add(contentScroll);
        Controls.Add(bottomPanel);
        Controls.Add(headerPanel);
    }

    private static Panel CreateField(string labelText, out TextBox textBox, string placeholder, bool isRequired = false, bool isNumeric = false, Color? foreColor = null)
    {
        var pnl = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };

        var lbl = new Label
        {
            Text = labelText,
            UseMnemonic = false,
            Font = AppTheme.FontBodyBold,
            ForeColor = isRequired ? AppTheme.AccentPrimary : AppTheme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 22,
            TextAlign = ContentAlignment.BottomLeft
        };

        textBox = new TextBox
        {
            Dock = DockStyle.Top,
            Font = isNumeric ? new Font("Segoe UI", 10.5f, FontStyle.Bold) : AppTheme.FontInput,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = foreColor ?? AppTheme.TextPrimary,
            PlaceholderText = placeholder,
            TextAlign = isNumeric ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };

        pnl.Controls.Add(textBox);
        pnl.Controls.Add(lbl);
        return pnl;
    }

    private void RecalculateRemaining()
    {
        if (_isCalculating) return;
        _isCalculating = true;
        try
        {
            decimal.TryParse(_txtTotalAmount.Text.Trim(), out decimal total);
            decimal.TryParse(_txtTotalPaid.Text.Trim(), out decimal paid);
            decimal remaining = Math.Max(0, total - paid);
            _txtTotalPending.Text = remaining.ToString("0.##");
            _txtTotalPending.ForeColor = remaining > 0 ? AppTheme.AccentDanger : AppTheme.AccentSuccess;
        }
        finally
        {
            _isCalculating = false;
        }
    }

    private void RecalculateFromRemaining()
    {
        if (_isCalculating) return;
        _isCalculating = true;
        try
        {
            decimal.TryParse(_txtTotalPaid.Text.Trim(), out decimal paid);
            decimal.TryParse(_txtTotalPending.Text.Trim(), out decimal remaining);
            decimal total = paid + remaining;
            _txtTotalAmount.Text = total.ToString("0.##");
        }
        finally
        {
            _isCalculating = false;
        }
    }

    private void LoadSupplierData()
    {
        if (_existingSupplier == null) return;

        _isCalculating = true;
        try
        {
            _txtName.Text = _existingSupplier.Name ?? "";
            _txtSupplierOf.Text = _existingSupplier.SupplierOf ?? "";
            _txtPhone.Text = _existingSupplier.Phone ?? "";
            _txtAddress.Text = _existingSupplier.Address ?? "";
            _txtTotalAmount.Text = _existingSupplier.TotalAmount.ToString("0.##");
            _txtTotalPaid.Text = _existingSupplier.TotalPaidAmount.ToString("0.##");
            _txtTotalPending.Text = _existingSupplier.TotalPendingAmount.ToString("0.##");
            _txtTotalPending.ForeColor = _existingSupplier.TotalPendingAmount > 0 ? AppTheme.AccentDanger : AppTheme.AccentSuccess;
            
            if (_existingSupplier.DueDate.HasValue)
            {
                _dtpDueDate.Checked = true;
                _dtpDueDate.Value = _existingSupplier.DueDate.Value;
            }
            else
            {
                _dtpDueDate.Checked = false;
            }

            _numAlertDays.Value = Math.Max(1, Math.Min(30, _existingSupplier.DueDateAlertDays));
        }
        finally
        {
            _isCalculating = false;
        }
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        string name = _txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            UIHelper.ShowWarning("Supplier Name is required.");
            _txtName.Focus();
            return;
        }

        string? supplierOf = string.IsNullOrWhiteSpace(_txtSupplierOf.Text.Trim()) ? null : _txtSupplierOf.Text.Trim();
        string? phone = string.IsNullOrWhiteSpace(_txtPhone.Text.Trim()) ? null : _txtPhone.Text.Trim();
        string? address = string.IsNullOrWhiteSpace(_txtAddress.Text.Trim()) ? null : _txtAddress.Text.Trim();

        // Parse numeric amounts directly
        decimal.TryParse(_txtTotalAmount.Text.Trim(), out decimal total);
        decimal.TryParse(_txtTotalPaid.Text.Trim(), out decimal paid);
        decimal.TryParse(_txtTotalPending.Text.Trim(), out decimal pending);

        if (total == 0 && (paid > 0 || pending > 0))
        {
            total = paid + pending;
        }

        SupplierDto = new SupplierDto
        {
            Id = _existingSupplier?.Id ?? 0,
            Name = name,
            SupplierOf = supplierOf,
            Phone = phone,
            Address = address,
            TotalAmount = total,
            TotalPaidAmount = paid,
            TotalPendingAmount = pending,
            DueDate = _dtpDueDate.Checked ? _dtpDueDate.Value.Date : null,
            DueDateAlertDays = (int)_numAlertDays.Value,
            IsActive = _existingSupplier?.IsActive ?? true
        };

        DialogResult = DialogResult.OK;
        Close();
    }
}

