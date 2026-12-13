using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplyReceiptActionDialog : Form
{
    private readonly SupplyShipmentDto _shipment;

    public SupplyReceiptActionDialog(SupplyShipmentDto shipment)
    {
        _shipment = shipment;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Supply Consignment Saved";
        Size = new Size(520, 360);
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

        var lblIcon = new Label
        {
            Text = "✅",
            Font = new Font("Segoe UI Emoji", 20f),
            AutoSize = true,
            Location = new Point(20, 15)
        };
        var lblTitle = new Label
        {
            Text = "Consignment Saved Successfully!",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.AccentSuccess,
            AutoSize = true,
            Location = new Point(60, 12)
        };
        var lblSubtitle = new Label
        {
            Text = $"Invoice/Ref: {_shipment.InvoiceNumber} | Party: {_shipment.PartyName}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(62, 40)
        };
        header.Controls.AddRange(new Control[] { lblIcon, lblTitle, lblSubtitle });

        var pnlContent = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            BackColor = AppTheme.BackgroundDark
        };

        var lblSummary = new Label
        {
            Text = $"Grand Total: Rs. {_shipment.TotalAmount:N2}\nPaid: Rs. {_shipment.PaidAmount:N2} | Balance Due: Rs. {_shipment.RemainingAmount:N2}\nItems: {_shipment.Items.Count} line items recorded and inventory synchronized.",
            Location = new Point(24, 20),
            Size = new Size(460, 65),
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextPrimary
        };

        var btnPrintThermal = new Button
        {
            Text = "🖨️ Direct Print (Thermal)",
            Location = new Point(24, 105),
            Size = new Size(220, 44),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Cursor = Cursors.Hand
        };
        btnPrintThermal.FlatAppearance.BorderSize = 0;
        btnPrintThermal.Click += (s, e) =>
        {
            var printer = new SupplyReceiptPrinter(_shipment);
            printer.Print(preview: false);
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnPreview = new Button
        {
            Text = "👁️ Print Preview / Receipt",
            Location = new Point(260, 105),
            Size = new Size(220, 44),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Cursor = Cursors.Hand
        };
        btnPreview.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnPreview.Click += (s, e) =>
        {
            var printer = new SupplyReceiptPrinter(_shipment);
            printer.Print(preview: true);
        };

        var btnDone = new Button
        {
            Text = "✓ Done & Return to List",
            Location = new Point(24, 165),
            Size = new Size(456, 40),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextSecondary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontBody,
            Cursor = Cursors.Hand
        };
        btnDone.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnDone.Click += (s, e) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        pnlContent.Controls.AddRange(new Control[] { lblSummary, btnPrintThermal, btnPreview, btnDone });

        Controls.Add(pnlContent);
        Controls.Add(header);
    }
}
