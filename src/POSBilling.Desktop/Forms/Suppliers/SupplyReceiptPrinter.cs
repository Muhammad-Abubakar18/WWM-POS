using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Common.Enums;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplyReceiptPrinter
{
    private readonly SupplyShipmentDto _shipment;
    private readonly string _businessName;
    private readonly string _businessPhone;
    private readonly string _businessAddress;
    private readonly string _currency;

    public SupplyReceiptPrinter(
        SupplyShipmentDto shipment,
        string businessName = "HS fitness & sports",
        string businessPhone = "",
        string businessAddress = "",
        string currency = "Rs.")
    {
        _shipment = shipment;
        _businessName = businessName;
        _businessPhone = businessPhone;
        _businessAddress = businessAddress;
        _currency = currency;
    }

    public void Print(bool preview = true, string? printerName = null)
    {
        using var pd = new PrintDocument();
        if (!string.IsNullOrEmpty(printerName))
        {
            pd.PrinterSettings.PrinterName = printerName;
        }

        pd.DefaultPageSettings.PaperSize = new PaperSize("Thermal80mm", 315, 1600);
        pd.DefaultPageSettings.Margins = new Margins(8, 8, 12, 12);
        pd.PrintPage += Pd_PrintPage;

        if (preview)
        {
            using var previewDlg = new PrintPreviewDialog
            {
                Document = pd,
                Width = 500,
                Height = 720,
                ShowIcon = false,
                Text = $"Supply Consignment Preview - {_shipment.InvoiceNumber}"
            };
            previewDlg.ShowDialog();
        }
        else
        {
            pd.Print();
        }
    }

    private void Pd_PrintPage(object sender, PrintPageEventArgs e)
    {
        var g = e.Graphics;
        if (g == null) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        int x = e.MarginBounds.Left;
        int y = e.MarginBounds.Top;
        int width = e.MarginBounds.Width;

        using var fontTitle = new Font("Segoe UI", 12f, FontStyle.Bold);
        using var fontHeader = new Font("Segoe UI", 10f, FontStyle.Bold);
        using var fontSub = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        using var fontBold = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        using var fontSmall = new Font("Segoe UI", 7.5f, FontStyle.Regular);
        using var fontSmallBold = new Font("Segoe UI", 7.5f, FontStyle.Bold);

        using var brushDark = new SolidBrush(Color.FromArgb(20, 20, 20));
        using var brushGray = new SolidBrush(Color.FromArgb(90, 90, 90));
        using var penDashed = new Pen(Color.FromArgb(160, 160, 160), 1f) { DashStyle = DashStyle.Dash };
        using var penSolid = new Pen(Color.FromArgb(50, 50, 50), 1.2f);

        // Header
        string title = _shipment.Type == SupplyType.Import ? "INWARD GOODS RECEIPT" : "OUTWARD EXPORT NOTE";
        DrawCenterText(g, _businessName.ToUpper(), fontTitle, brushDark, x, ref y, width);
        if (!string.IsNullOrWhiteSpace(_businessAddress))
            DrawCenterText(g, _businessAddress, fontSmall, brushGray, x, ref y, width);
        if (!string.IsNullOrWhiteSpace(_businessPhone))
            DrawCenterText(g, $"Tel: {_businessPhone}", fontSmall, brushGray, x, ref y, width);

        y += 4;
        g.DrawLine(penSolid, x, y, x + width, y);
        y += 6;

        DrawCenterText(g, $"=== {title} ===", fontHeader, brushDark, x, ref y, width);
        y += 2;

        // Metadata
        DrawTwoCol(g, "Invoice / Ref #:", _shipment.InvoiceNumber, fontSub, fontBold, brushDark, x, ref y, width);
        DrawTwoCol(g, "Order Date:", _shipment.OrderDate.ToString("dd-MMM-yyyy"), fontSub, fontSub, brushDark, x, ref y, width);
        DrawTwoCol(g, "Party / Supplier:", _shipment.PartyName, fontSub, fontBold, brushDark, x, ref y, width);
        if (!string.IsNullOrWhiteSpace(_shipment.ContactPhone))
            DrawTwoCol(g, "Contact:", _shipment.ContactPhone, fontSub, fontSub, brushDark, x, ref y, width);
        if (!string.IsNullOrWhiteSpace(_shipment.CountryOrPort))
            DrawTwoCol(g, "Port / Country:", _shipment.CountryOrPort, fontSub, fontSub, brushDark, x, ref y, width);
        DrawTwoCol(g, "Status:", _shipment.ShipmentStatus.ToString().ToUpper(), fontSub, fontBold, brushDark, x, ref y, width);

        y += 4;
        g.DrawLine(penDashed, x, y, x + width, y);
        y += 6;

        int totalQuantity = _shipment.Items.Sum(i => i.Quantity);

        // Table Header
        g.DrawString("ITEM / VARIANT", fontSmallBold, brushDark, x, y);
        g.DrawString($"QTY ({totalQuantity})", fontSmallBold, brushDark, x + width - 110, y);
        g.DrawString("RATE", fontSmallBold, brushDark, x + width - 75, y);
        g.DrawString("TOTAL", fontSmallBold, brushDark, x + width - 40, y);
        y += 16;
        g.DrawLine(penDashed, x, y, x + width, y);
        y += 6;

        // Items
        foreach (var item in _shipment.Items)
        {
            string name = item.ProductName;
            if (!string.IsNullOrWhiteSpace(item.SelectedSize) || !string.IsNullOrWhiteSpace(item.SelectedColor))
            {
                name += $" ({item.SelectedSize} / {item.SelectedColor})";
            }

            g.DrawString(name, fontSmallBold, brushDark, new RectangleF(x, y, width - 115, 28));
            g.DrawString(item.Quantity.ToString(), fontSmall, brushDark, x + width - 110, y);
            g.DrawString(item.UnitPrice.ToString("N0"), fontSmall, brushDark, x + width - 75, y);
            g.DrawString(item.TotalPrice.ToString("N0"), fontSmallBold, brushDark, x + width - 40, y);
            y += 20;
            g.DrawLine(penDashed, x, y, x + width, y);
            y += 4;
        }

        y += 2;
        g.DrawLine(penSolid, x, y, x + width, y);
        y += 6;

        // Totals
        DrawTwoCol(g, "Total Quantity:", $"{totalQuantity}", fontSub, fontBold, brushDark, x, ref y, width);
        DrawTwoCol(g, "SubTotal:", $"{_currency} {_shipment.SubTotal:N2}", fontSub, fontSub, brushDark, x, ref y, width);
        if (_shipment.TaxAmount > 0)
            DrawTwoCol(g, "Tax / VAT:", $"{_currency} {_shipment.TaxAmount:N2}", fontSub, fontSub, brushDark, x, ref y, width);
        if (_shipment.DiscountAmount > 0)
            DrawTwoCol(g, "Discount:", $"-{_currency} {_shipment.DiscountAmount:N2}", fontSub, fontSub, brushDark, x, ref y, width);

        y += 2;
        g.DrawLine(penDashed, x, y, x + width, y);
        y += 4;

        DrawTwoCol(g, "GRAND TOTAL:", $"{_currency} {_shipment.TotalAmount:N2}", fontHeader, fontHeader, brushDark, x, ref y, width);
        DrawTwoCol(g, "Paid Amount:", $"{_currency} {_shipment.PaidAmount:N2}", fontSub, fontBold, brushDark, x, ref y, width);
        DrawTwoCol(g, "Balance Due:", $"{_currency} {_shipment.RemainingAmount:N2}", fontHeader, fontHeader, brushDark, x, ref y, width);

        if (_shipment.DueDate.HasValue)
        {
            DrawTwoCol(g, "Payment Due Date:", _shipment.DueDate.Value.ToString("dd-MMM-yyyy"), fontSmallBold, fontSmallBold, brushDark, x, ref y, width);
        }

        y += 6;
        g.DrawLine(penDashed, x, y, x + width, y);
        y += 8;

        if (!string.IsNullOrWhiteSpace(_shipment.Notes))
        {
            g.DrawString($"Notes: {_shipment.Notes}", fontSmall, brushDark, new RectangleF(x, y, width, 30));
            y += 24;
        }

        y += 16;
        DrawCenterText(g, "Authorized Signature: __________________", fontSmall, brushDark, x, ref y, width);
        y += 8;
        DrawCenterText(g, "Thank you for partnering with us!", fontSmall, brushGray, x, ref y, width);
        y += 6;
        DrawCenterText(g, $"Printed: {DateTime.Now:yyyy-MM-dd HH:mm:ss}", fontSmall, brushGray, x, ref y, width);

        e.HasMorePages = false;
    }

    private static void DrawCenterText(Graphics g, string text, Font font, Brush brush, int x, ref int y, int width)
    {
        var size = g.MeasureString(text, font);
        float posX = x + (width - size.Width) / 2f;
        g.DrawString(text, font, brush, Math.Max(x, posX), y);
        y += (int)size.Height + 2;
    }

    private static void DrawTwoCol(Graphics g, string label, string val, Font fLabel, Font fVal, Brush brush, int x, ref int y, int width)
    {
        g.DrawString(label, fLabel, brush, x, y);
        var size = g.MeasureString(val, fVal);
        g.DrawString(val, fVal, brush, x + width - size.Width, y);
        y += Math.Max((int)fLabel.GetHeight() + 3, (int)fVal.GetHeight() + 3);
    }
}
