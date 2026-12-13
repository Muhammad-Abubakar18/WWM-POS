using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public sealed class AddOutsourceItemDialog : Form
{
    private TextBox _txtItemName = null!;
    private NumericUpDown _numQuantity = null!;
    private TextBox _txtSellingPrice = null!;
    private TextBox _txtSupplierName = null!;
    private TextBox _txtUnitCost = null!;
    private Panel _pnlPreview = null!;
    private Label _lblProfitPreview = null!;
    private Button _btnAdd = null!;
    private Button _btnCancel = null!;

    public OutsourceItemResult? Result { get; private set; }

    public record OutsourceItemResult(
        string ItemName,
        int Quantity,
        decimal SellingPrice,
        string? SupplierName,
        decimal UnitCost,
        bool IsCostSettled
    );

    public AddOutsourceItemDialog()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Add Outsource / Arranged Product";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(540, 570);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var cardPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            BackColor = AppTheme.BackgroundPanel
        };

        // Header Panel with Teal Icon & Clean Text
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = Color.Transparent
        };

        var lblIcon = new Label
        {
            Text = "🤝",
            Font = new Font("Segoe UI Emoji", 20f),
            Location = new Point(0, 4),
            Size = new Size(40, 40),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblHeader = new Label
        {
            Text = "Add Outsource / Arranged Item",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(44, 4)
        };

        var lblSubheader = new Label
        {
            Text = "Sell items arranged on-demand from neighbor shopkeepers without store stock.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(44, 30),
            MaximumSize = new Size(430, 0)
        };

        pnlHeader.Controls.Add(lblIcon);
        pnlHeader.Controls.Add(lblHeader);
        pnlHeader.Controls.Add(lblSubheader);

        // Body Content Panel
        var bodyPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 10, 0, 0)
        };

        int curY = 0;

        // 1. Item Name
        var lblName = new Label
        {
            Text = "Item Name / Description *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(0, curY)
        };
        curY += 22;

        _txtItemName = new TextBox
        {
            Location = new Point(0, curY),
            Size = new Size(475, 32),
            Font = new Font("Segoe UI", 10.5f),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        curY += 44;

        // 2. Quantity & Selling Price (side-by-side)
        var lblQty = new Label
        {
            Text = "Quantity *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(0, curY)
        };

        var lblPrice = new Label
        {
            Text = "Customer Selling Price (PKR) *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(175, curY)
        };
        curY += 22;

        _numQuantity = new NumericUpDown
        {
            Location = new Point(0, curY),
            Size = new Size(155, 32),
            Font = new Font("Segoe UI", 10.5f),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Minimum = 1,
            Maximum = 1000,
            Value = 1
        };
        _numQuantity.ValueChanged += (s, e) => UpdateProfitPreview();

        _txtSellingPrice = new TextBox
        {
            Location = new Point(175, curY),
            Size = new Size(300, 32),
            Font = new Font("Segoe UI", 10.5f),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _txtSellingPrice.TextChanged += (s, e) => UpdateProfitPreview();
        curY += 44;

        // 3. Neighbor Shop Name / Source
        var lblSupplier = new Label
        {
            Text = "Neighbor / Source Shop Name (Optional)",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(0, curY)
        };
        curY += 22;

        _txtSupplierName = new TextBox
        {
            Location = new Point(0, curY),
            Size = new Size(475, 32),
            Font = new Font("Segoe UI", 10.5f),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        curY += 44;

        // 4. Base Purchase Cost paid to Neighbor (Optional)
        var lblCost = new Label
        {
            Text = "Base Cost Paid to Neighbor (PKR) (Optional)",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(0, curY)
        };
        curY += 22;

        _txtUnitCost = new TextBox
        {
            Location = new Point(0, curY),
            Size = new Size(475, 32),
            Font = new Font("Segoe UI", 10.5f),
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _txtUnitCost.TextChanged += (s, e) => UpdateProfitPreview();
        curY += 46;

        // 5. Live Profit Preview Panel
        _pnlPreview = new Panel
        {
            Location = new Point(0, curY),
            Size = new Size(475, 52),
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(14, 8, 14, 8)
        };
        _pnlPreview.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlPreview.Width - 1, _pnlPreview.Height - 1);
        };

        _lblProfitPreview = new Label
        {
            Text = "⏳ Base cost can be entered now or settled later in 'Outsource Products' tab.",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _pnlPreview.Controls.Add(_lblProfitPreview);

        bodyPanel.Controls.Add(lblName);
        bodyPanel.Controls.Add(_txtItemName);
        bodyPanel.Controls.Add(lblQty);
        bodyPanel.Controls.Add(lblPrice);
        bodyPanel.Controls.Add(_numQuantity);
        bodyPanel.Controls.Add(_txtSellingPrice);
        bodyPanel.Controls.Add(lblSupplier);
        bodyPanel.Controls.Add(_txtSupplierName);
        bodyPanel.Controls.Add(lblCost);
        bodyPanel.Controls.Add(_txtUnitCost);
        bodyPanel.Controls.Add(_pnlPreview);

        // Footer Actions Panel
        var pnlFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 50,
            BackColor = Color.Transparent
        };

        _btnAdd = new Button
        {
            Text = "✓ Add to Order",
            Size = new Size(160, 42),
            Location = new Point(315, 6),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
        };
        AppTheme.StylePrimaryButton(_btnAdd);
        _btnAdd.Click += BtnAdd_Click;

        _btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(100, 42),
            Location = new Point(205, 6),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 10f)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        pnlFooter.Controls.Add(_btnAdd);
        pnlFooter.Controls.Add(_btnCancel);

        cardPanel.Controls.Add(bodyPanel);
        cardPanel.Controls.Add(pnlHeader);
        cardPanel.Controls.Add(pnlFooter);

        Controls.Add(cardPanel);
    }

    private void UpdateProfitPreview()
    {
        decimal.TryParse(_txtSellingPrice.Text.Trim(), out var price);
        decimal.TryParse(_txtUnitCost.Text.Trim(), out var cost);
        int qty = (int)_numQuantity.Value;

        if (cost > 0 && price > 0)
        {
            decimal totalRevenue = price * qty;
            decimal totalCost = cost * qty;
            decimal profit = totalRevenue - totalCost;
            decimal margin = totalRevenue > 0 ? (profit / totalRevenue) * 100m : 0m;

            if (profit >= 0)
            {
                _pnlPreview.BackColor = Color.FromArgb(240, 253, 244); // Light Green
                _lblProfitPreview.Text = $"💎 Profit: PKR {profit:N0} ({margin:F1}% Margin)  |  Rev: PKR {totalRevenue:N0}, Cost: PKR {totalCost:N0}";
                _lblProfitPreview.ForeColor = Color.FromArgb(21, 128, 61);
            }
            else
            {
                _pnlPreview.BackColor = Color.FromArgb(254, 242, 242); // Light Red
                _lblProfitPreview.Text = $"⚠️ Loss: -PKR {Math.Abs(profit):N0} ({margin:F1}% Margin)";
                _lblProfitPreview.ForeColor = Color.FromArgb(185, 28, 28);
            }
        }
        else if (price > 0)
        {
            _pnlPreview.BackColor = Color.FromArgb(254, 249, 195); // Light Amber
            _lblProfitPreview.Text = $"⏳ Revenue: PKR {(price * qty):N0}. Base purchase cost can be settled in 'Outsource Products' tab.";
            _lblProfitPreview.ForeColor = Color.FromArgb(161, 98, 7);
        }
        else
        {
            _pnlPreview.BackColor = Color.FromArgb(248, 250, 252); // Neutral Slate
            _lblProfitPreview.Text = "⏳ Base cost can be entered now or settled later in 'Outsource Products' tab.";
            _lblProfitPreview.ForeColor = AppTheme.TextSecondary;
        }
        _pnlPreview.Invalidate();
    }

    private void BtnAdd_Click(object? sender, EventArgs e)
    {
        var itemName = _txtItemName.Text.Trim();
        if (string.IsNullOrWhiteSpace(itemName))
        {
            UIHelper.ShowWarning("Please enter an item name or description.");
            _txtItemName.Focus();
            return;
        }

        if (!decimal.TryParse(_txtSellingPrice.Text.Trim(), out var sellingPrice) || sellingPrice <= 0)
        {
            UIHelper.ShowWarning("Please enter a valid customer selling price greater than zero.");
            _txtSellingPrice.Focus();
            return;
        }

        decimal.TryParse(_txtUnitCost.Text.Trim(), out var unitCost);
        if (unitCost < 0) unitCost = 0;

        int qty = (int)_numQuantity.Value;
        var supplier = string.IsNullOrWhiteSpace(_txtSupplierName.Text) ? null : _txtSupplierName.Text.Trim();
        bool isSettled = unitCost > 0;

        Result = new OutsourceItemResult(
            ItemName: itemName,
            Quantity: qty,
            SellingPrice: sellingPrice,
            SupplierName: supplier,
            UnitCost: unitCost,
            IsCostSettled: isSettled
        );

        DialogResult = DialogResult.OK;
        Close();
    }
}
