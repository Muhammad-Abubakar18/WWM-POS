using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Common.Enums;

namespace POSBilling.Desktop.Helpers;

public class ReceiptPrinter
{
    private readonly SaleDto _sale;
    private readonly string _businessName;
    private readonly string _businessPhone;
    private readonly string _businessAddress;
    private readonly string _footerText;
    private readonly string _currency;
    private readonly string _receiptHeader;
    private readonly string _logoBase64;
    private readonly ReceiptCustomizationDto _config;
    
    public bool IsKitchenReceipt { get; set; } = false;

    public ReceiptPrinter(
        SaleDto sale,
        string businessName,
        string businessPhone,
        string businessAddress,
        string receiptHeader,
        string footerText,
        string currency,
        string logoBase64 = "",
        ReceiptCustomizationDto? config = null)
    {
        _sale = sale;
        _businessName = businessName;
        _businessPhone = businessPhone;
        _businessAddress = businessAddress;
        _receiptHeader = receiptHeader;
        _footerText = footerText;
        _currency = currency;
        _logoBase64 = logoBase64;
        _config = config ?? ReceiptCustomizationDto.Get80mmDefault();
    }

    public void Print(bool preview = true, string? printerName = null)
    {
        if (PrinterSettings.InstalledPrinters.Count == 0)
        {
            SaveWithDialog();
            return;
        }

        using var pd = new PrintDocument();
        
        if (!string.IsNullOrEmpty(printerName))
        {
            pd.PrinterSettings.PrinterName = printerName;
        }
        
        int paperWidth = _config.PaperSize == "58mm" ? 225 : 320;
        float startY = Math.Max(4, _config.SectionSpacing);
        float printWidth = _config.PrintableWidth > 0 ? _config.PrintableWidth : (_config.PaperSize == "58mm" ? 185f : 270f);
        float leftX = Math.Max(0, _config.LeftMargin);

        // Measure exact receipt height so long receipts never clip and bottom feed clears the tear bar
        int dynamicHeight = 1400;
        using (var measureBmp = new Bitmap(1, 1))
        using (var measureG = Graphics.FromImage(measureBmp))
        {
            float measuredEndY = DrawReceipt(measureG, leftX, startY, printWidth, measureOnly: true);
            dynamicHeight = Math.Max(300, (int)Math.Ceiling(measuredEndY + 65f));
        }

        pd.DefaultPageSettings.PaperSize = new PaperSize("Custom", paperWidth, dynamicHeight);
        pd.DefaultPageSettings.Margins = new Margins(4, 4, 10, 10);
        
        pd.PrintPage += Pd_PrintPage;

        if (preview)
        {
            using var previewDlg = new PrintPreviewDialog
            {
                Document = pd,
                Width = 680,
                Height = 820,
                StartPosition = FormStartPosition.CenterScreen,
                ShowIcon = false,
                Text = "Receipt Print Preview (Press Enter to Print, Esc to Close)"
            };
            ConfigurePrintPreview(previewDlg, pd, 1.5);
            previewDlg.ShowDialog();
        }
        else
        {
            pd.Print();
        }
    }

    public static void ConfigurePrintPreview(PrintPreviewDialog previewDlg, PrintDocument pd, double zoom = 1.5)
    {
        previewDlg.KeyPreview = true;
        previewDlg.Shown += (_, __) =>
        {
            previewDlg.PrintPreviewControl.AutoZoom = false;
            previewDlg.PrintPreviewControl.Zoom = zoom;
            previewDlg.Activate();
        };
        previewDlg.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                pd.Print();
                previewDlg.Close();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                previewDlg.Close();
            }
        };
    }

    public bool SaveToFile(string filePath)
    {
        try
        {
            using var bmp = GeneratePreview(_sale, _businessName, _businessPhone, _businessAddress, _currency, _config, _logoBase64);
            bmp.Save(filePath, System.Drawing.Imaging.ImageFormat.Png);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool SaveWithDialog()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "PNG Image (*.png)|*.png",
            Title = "Download Receipt",
            FileName = IsKitchenReceipt ? $"KitchenTicket_{_sale.InvoiceNumber}.png" : $"Receipt_{_sale.InvoiceNumber}.png",
            InitialDirectory = POSBilling.Common.Helpers.AppPathHelper.GetReceiptsDirectory()
        };

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            if (SaveToFile(dialog.FileName))
            {
                MessageBox.Show("Receipt downloaded successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            else
            {
                MessageBox.Show("Failed to save receipt image.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        return false;
    }

    private void Pd_PrintPage(object sender, PrintPageEventArgs e)
    {
        var g = e.Graphics;
        if (g == null) return;

        bool is58 = _config.PaperSize == "58mm";
        float printWidth = _config.PrintableWidth > 0 ? _config.PrintableWidth : (is58 ? 185f : 270f);
        float x = Math.Max(0, _config.LeftMargin);

        if (e.PageBounds.Width > 0 && x + printWidth > e.PageBounds.Width)
        {
            printWidth = Math.Max(120, e.PageBounds.Width - x - 4);
        }

        float endY = DrawReceipt(g, x, Math.Max(4, _config.SectionSpacing), printWidth);

        // Force Windows thermal drivers (XP-80C / POS-80) to advance paper past the tear bar
        using (var feedBrush = new SolidBrush(Color.FromArgb(254, 254, 254)))
        {
            g.FillRectangle(feedBrush, x, endY + 55f, 2f, 2f);
        }
        e.HasMorePages = false;
    }

    public static Bitmap GeneratePreview(
        SaleDto sale,
        string businessName,
        string businessPhone,
        string businessAddress,
        string currency,
        ReceiptCustomizationDto config,
        string logoBase64 = "")
    {
        bool is58 = config.PaperSize == "58mm";
        float printWidth = config.PrintableWidth > 0 ? config.PrintableWidth : (is58 ? 185f : 270f);
        float leftMargin = Math.Max(2, config.LeftMargin);
        int canvasWidth = (int)Math.Ceiling(printWidth + leftMargin * 2 + 8);

        // First pass: measure height
        using var tempBmp = new Bitmap(1, 1);
        using var tempG = Graphics.FromImage(tempBmp);
        var printer = new ReceiptPrinter(sale, businessName, businessPhone, businessAddress, config.HeaderNote, config.FooterNote, currency, logoBase64, config);
        float actualHeight = printer.DrawReceipt(tempG, leftMargin, Math.Max(4, config.SectionSpacing), printWidth, measureOnly: true);

        int totalHeight = Math.Max(260, (int)Math.Ceiling(actualHeight) + 25);
        var previewBmp = new Bitmap(canvasWidth, totalHeight);
        using var g = Graphics.FromImage(previewBmp);
        g.Clear(Color.White);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        printer.DrawReceipt(g, leftMargin, Math.Max(4, config.SectionSpacing), printWidth, measureOnly: false);
        return previewBmp;
    }

    private float DrawReceipt(Graphics g, float x, float startY, float width, bool measureOnly = false)
    {
        string fontName = !string.IsNullOrEmpty(_config.FontFamily) ? _config.FontFamily : "Courier New";
        using var fontTitle = new Font(fontName, _config.HeaderFontSize, FontStyle.Bold);
        using var fontBody = new Font(fontName, _config.BodyFontSize, FontStyle.Regular);
        using var fontBold = new Font(fontName, _config.BodyFontSize, FontStyle.Bold);
        using var fontTotal = new Font(fontName, _config.TotalFontSize, FontStyle.Bold);
        using var fontFooter = new Font(fontName, _config.FooterFontSize, FontStyle.Regular);
        using var fontFooterBold = new Font(fontName, _config.FooterFontSize, FontStyle.Bold);

        using var brush = new SolidBrush(Color.Black);
        using var pen = new Pen(Color.Black, 1);
        using var thickPen = new Pen(Color.Black, 1.5f);

        var formatLeft = new StringFormat { Alignment = StringAlignment.Near };
        var formatCenter = new StringFormat { Alignment = StringAlignment.Center };
        var formatRight = new StringFormat { Alignment = StringAlignment.Far };

        float y = startY;
        int gap = Math.Max(2, _config.SectionSpacing);

        float MeasureH(string text, Font f, float w) => g.MeasureString(text, f, new SizeF(Math.Max(10, w), 2000)).Height;
        
        void DrawCentered(string text, Font f)
        {
            float h = MeasureH(text, f, width);
            if (!measureOnly) g.DrawString(text, f, brush, new RectangleF(x, y, width, h), formatCenter);
            y += h + 2;
        }
        
        void DrawLeftRight(string left, string right, Font f)
        {
            float lW = g.MeasureString(left, f).Width + 2;
            float rW = Math.Max(10, width - lW);
            float lh = MeasureH(left, f, lW);
            float rh = MeasureH(right, f, rW);
            float maxH = Math.Max(lh, rh);
            if (!measureOnly)
            {
                g.DrawString(left, f, brush, new RectangleF(x, y, lW, maxH), formatLeft);
                g.DrawString(right, f, brush, new RectangleF(x + lW, y, rW, maxH), formatRight);
            }
            y += maxH + Math.Max(1, gap / 2);
        }

        // 1. Header Logo
        if (!IsKitchenReceipt && _config.ShowLogo && !string.IsNullOrEmpty(_logoBase64))
        {
            try
            {
                var bytes = Convert.FromBase64String(_logoBase64);
                using var ms = new System.IO.MemoryStream(bytes);
                using var img = Image.FromStream(ms);
                float logoWidth = _config.PaperSize == "58mm" ? Math.Min(width * 0.45f, 75) : Math.Min(width * 0.45f, 105);
                float logoHeight = (float)img.Height / img.Width * logoWidth;
                float logoX = x + (width - logoWidth) / 2;
                if (!measureOnly) g.DrawImage(img, logoX, y, logoWidth, logoHeight);
                y += logoHeight + gap;
            }
            catch { /* Ignore invalid logo */ }
        }

        // 2. Header Text
        if (IsKitchenReceipt)
        {
            DrawCentered("KITCHEN / STORE COPY", fontTitle);
            y += gap;
            if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
            y += gap;
        }
        else
        {
            if (_config.ShowStoreName && !string.IsNullOrEmpty(_businessName))
            {
                DrawCentered(_businessName, fontTitle);
                y += Math.Max(1, gap / 2);
            }

            if (_config.ShowAddress && !string.IsNullOrEmpty(_businessAddress))
            {
                DrawCentered(_businessAddress, fontBody);
            }

            if (_config.ShowPhone && !string.IsNullOrEmpty(_businessPhone))
            {
                DrawCentered("Phone: " + _businessPhone, fontBody);
            }

            if (_config.ShowHeaderNote && !string.IsNullOrEmpty(_receiptHeader))
            {
                y += Math.Max(1, gap / 2);
                DrawCentered(_receiptHeader, fontBody);
            }

            y += gap;
            pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
            if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
            pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Solid;
            y += gap;
        }

        // 3. Invoice Metadata
        if (_config.ShowInvoiceNumber)
        {
            string invDisplay = _sale.IsEdited ? $"{_sale.InvoiceNumber} (Edited)" : _sale.InvoiceNumber;
            DrawLeftRight("Inv#:", invDisplay, fontBody);
        }

        if (_config.ShowDateTime)
            DrawLeftRight("Date:", _sale.SaleDate.ToString("yyyy-MM-dd HH:mm"), fontBody);

        if (_config.ShowPaymentMethod)
        {
            DrawLeftRight("Order:", _sale.OrderType.ToString(), fontBody);
            string paymentDisplay = _sale.PaymentMethod switch
            {
                PaymentMethod.PayLater => "Pay Later (Credit)",
                PaymentMethod.Card => "Online / Card",
                PaymentMethod.Split => "Split (Cash + Online)",
                _ => _sale.PaymentMethod.ToString()
            };
            DrawLeftRight("Payment:", paymentDisplay, fontBody);

            if (_sale.Status == SaleStatus.Pending)
            {
                DrawLeftRight("Status:", "PENDING BILL", fontBold);
            }
        }
        
        if (_config.ShowSalesman && !string.IsNullOrWhiteSpace(_sale.SalesmanName))
        {
            DrawLeftRight("Salesman:", _sale.SalesmanName, fontBody);
        }

        if (_config.ShowCustomer && !string.IsNullOrWhiteSpace(_sale.CustomerName))
        {
            DrawLeftRight("Customer:", _sale.CustomerName, fontBody);
            if (!string.IsNullOrWhiteSpace(_sale.CustomerPhone))
            {
                DrawLeftRight("Phone:", _sale.CustomerPhone, fontBody);
            }
        }

        y += 5;
        if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
        y += 4;

        // 4. Line Items Table
        int totalQuantity = _sale.Items.Sum(i => i.Quantity);
        string FmtAmt(decimal val) => val % 1 == 0 ? $"{val:0}" : $"{val:0.00}";

        if (IsKitchenReceipt)
        {
            float kQtyW = width * 0.28f;
            float kItemW = width * 0.72f;
            
            string kHeaderQty = $"Qty ({totalQuantity})";
            float kHeaderH = MeasureH(kHeaderQty, fontBold, kQtyW);
            if (!measureOnly)
            {
                g.DrawString(kHeaderQty, fontBold, brush, new RectangleF(x, y, kQtyW, kHeaderH), formatLeft);
                g.DrawString("Item", fontBold, brush, new RectangleF(x + kQtyW, y, kItemW, kHeaderH), formatLeft);
            }
            y += kHeaderH + 4;
            if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
            y += 4;

            foreach (var item in _sale.Items)
            {
                string qtyStr = item.Quantity.ToString();
                string nameStr = FormatProductName(item);

                float itemH = MeasureH(nameStr, fontTotal, kItemW);
                float singleH = MeasureH(qtyStr, fontTotal, kQtyW);
                float rowH = Math.Max(itemH, singleH);

                if (!measureOnly)
                {
                    g.DrawString(qtyStr, fontTotal, brush, new RectangleF(x, y, kQtyW, rowH), formatLeft);
                    g.DrawString(nameStr, fontTotal, brush, new RectangleF(x + kQtyW, y, kItemW, rowH), formatLeft);
                }
                
                y += rowH + 3;
                if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
                y += 3;
            }
        }
        else
        {
            bool is58 = _config.PaperSize == "58mm";
            float itemW = is58 ? width * 0.38f : width * 0.42f;
            float qtyW = is58 ? width * 0.18f : width * 0.18f;
            float priceW = is58 ? width * 0.22f : width * 0.20f;
            float totalW = is58 ? width * 0.22f : width * 0.20f;

            float itemX = x;
            float qtyX = itemX + itemW;
            float priceX = qtyX + qtyW;
            float totalX = priceX + priceW;

            string headerItem = is58 ? "Item" : "Item Name";
            string headerQty = $"Qty ({totalQuantity})";
            string headerPrice = is58 ? "Rate" : "Rate";

            float headerH = MeasureH(headerItem, fontBold, itemW);
            if (!measureOnly)
            {
                g.DrawString(headerItem, fontBold, brush, new RectangleF(itemX, y, itemW, headerH), formatLeft);
                g.DrawString(headerQty, fontBold, brush, new RectangleF(qtyX, y, qtyW, headerH), formatLeft);
                g.DrawString(headerPrice, fontBold, brush, new RectangleF(priceX, y, priceW, headerH), formatRight);
                g.DrawString("Total", fontBold, brush, new RectangleF(totalX, y, totalW, headerH), formatRight);
            }
            y += headerH + Math.Max(2, gap / 2);
            if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
            y += Math.Max(2, gap / 2);

            foreach (var item in _sale.Items)
            {
                string qtyStr = item.Quantity.ToString();
                string nameStr = FormatProductName(item);
                string priceStr = !string.IsNullOrWhiteSpace(item.CustomPrices)
                    ? item.CustomPrices
                    : FmtAmt(item.UnitPrice);
                string totalStr = FmtAmt(item.TotalPrice);

                float itemH = MeasureH(nameStr, fontBody, itemW);
                float priceH = MeasureH(priceStr, fontBody, priceW);
                float singleH = MeasureH("1", fontBody, qtyW);
                float rowH = Math.Max(itemH, Math.Max(priceH, singleH));

                if (!measureOnly)
                {
                    g.DrawString(nameStr, fontBody, brush, new RectangleF(itemX, y, itemW, rowH), formatLeft);
                    g.DrawString(qtyStr, fontBody, brush, new RectangleF(qtyX, y, qtyW, rowH), formatLeft);
                    g.DrawString(priceStr, fontBody, brush, new RectangleF(priceX, y, priceW, rowH), formatRight);
                    g.DrawString(totalStr, fontBody, brush, new RectangleF(totalX, y, totalW, rowH), formatRight);
                }
                y += rowH + 2;
                if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
                y += Math.Max(2, gap / 2);
            }

            y += Math.Max(1, gap / 2);
            if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
            y += gap;

            // 5. Financial Summary & Totals
            DrawLeftRight("Total Quantity:", $"{totalQuantity}", fontBody);
            if (_config.ShowTaxSummary)
            {
                DrawLeftRight("SubTotal:", $"{_currency} {FmtAmt(_sale.SubTotal)}", fontBody);
                
                if (_sale.DiscountAmount > 0)
                {
                    DrawLeftRight("Discount:", $"-{_currency} {FmtAmt(_sale.DiscountAmount)}", fontBody);
                }

                if (_sale.ReturnAmount > 0)
                {
                    DrawLeftRight("Return Amount:", $"-{_currency} {FmtAmt(_sale.ReturnAmount)}", fontBody);
                }

                if (_sale.TaxAmount > 0)
                {
                    string taxLabel = _sale.TaxPercent > 0 ? $"Tax ({_sale.TaxPercent:0}%):" : "Tax:";
                    DrawLeftRight(taxLabel, $"{_currency} {FmtAmt(_sale.TaxAmount)}", fontBody);
                }
                y += Math.Max(2, gap / 2);
            }

            if (_sale.PreviousPendingAmount > 0)
            {
                DrawLeftRight("Prev. Pending:", $"{_currency} {FmtAmt(_sale.PreviousPendingAmount)}", fontBody);
                y += Math.Max(2, gap / 2);
            }

            if (!measureOnly)
            {
                g.DrawLine(thickPen, x, y, x + width, y);
                g.DrawLine(thickPen, x, y + 2, x + width, y + 2);
            }
            y += gap;

            DrawLeftRight("TOTAL AMOUNT:", $"{_currency} {FmtAmt(_sale.TotalAmount)}", fontTotal);

            if (!measureOnly)
            {
                g.DrawLine(thickPen, x, y, x + width, y);
                g.DrawLine(thickPen, x, y + 2, x + width, y + 2);
            }
            y += gap;

            decimal pendingDue = Math.Max(0, _sale.TotalAmount - _sale.PaidAmount);
            bool isPendingBill = _sale.Status == SaleStatus.Pending || _sale.PaymentMethod == PaymentMethod.PayLater || pendingDue > 0;

            if (isPendingBill)
            {
                DrawLeftRight("Paid Amount:", $"{_currency} {FmtAmt(_sale.PaidAmount)}", fontBold);
                DrawLeftRight("PENDING DUE:", $"{_currency} {FmtAmt(pendingDue)}", fontBold);

                if (_sale.ChangeAmount > 0)
                {
                    DrawLeftRight("Change:", $"{_currency} {FmtAmt(_sale.ChangeAmount)}", fontBody);
                }
                y += Math.Max(2, gap / 2);
            }
            else if (_config.ShowChangeReturn)
            {
                DrawLeftRight("Paid Amount:", $"{_currency} {FmtAmt(_sale.PaidAmount)}", fontBody);
                if (_sale.PaymentMethod == PaymentMethod.Split && _sale.Payments != null && _sale.Payments.Any())
                {
                    foreach (var sp in _sale.Payments)
                    {
                        string spLabel = sp.Method == PaymentMethod.Cash
                            ? "  Cash Paid:"
                            : $"  {ExtractSplitOnlineLabel(sp.Reference)}:";
                        DrawLeftRight(spLabel, $"{_currency} {FmtAmt(sp.Amount)}", fontBody);
                    }
                }
                DrawLeftRight("Change:", $"{_currency} {FmtAmt(_sale.ChangeAmount)}", fontBody);
                y += Math.Max(2, gap / 2);
            }

            // 6. Return Policy & Footer Notes
            if (_config.ShowReturnPolicy && !string.IsNullOrEmpty(_config.ReturnPolicy))
            {
                y += gap;
                pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dot;
                if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
                pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Solid;
                y += Math.Max(2, gap / 2);
                DrawCentered(_config.ReturnPolicy, fontFooter);
            }

            if (_config.ShowFooterNote && !string.IsNullOrEmpty(_footerText))
            {
                y += gap;
                DrawCentered(_footerText, fontFooterBold);
            }
        }

        // 7. Barcode
        if (!IsKitchenReceipt && _config.ShowBarcode)
        {
            y += 6;
            using var bcPen = new Pen(Color.Black, 2);
            float bcX = x + (width / 2) - 45;
            for (int i = 0; i < 18; i++)
            {
                bcPen.Width = (i % 3 == 0) ? 3 : 1;
                if (!measureOnly) g.DrawLine(bcPen, bcX, y, bcX, y + 22);
                bcX += 5;
            }
            y += 26;
            DrawCentered(_sale.InvoiceNumber, fontBody);
        }

        // 8. Mandatory Developer Credit (Permanent footer on all receipts)
        y += 6;
        pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dot;
        if (!measureOnly) g.DrawLine(pen, x, y, x + width, y);
        pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Solid;
        y += 3;

        using var fontDev = new Font(fontName, Math.Max(5.5f, Math.Min(6.5f, _config.FooterFontSize - 2.0f)), FontStyle.Regular);
        DrawCentered("POS By www.looperofficial.com", fontDev);
        DrawCentered("03328534807", fontDev);

        y += 10;
        return y;
    }

    private static string ExtractSplitOnlineLabel(string? reference)
    {
        if (!string.IsNullOrWhiteSpace(reference))
        {
            int start = reference.IndexOf('(');
            int end = reference.IndexOf(')');
            if (start >= 0 && end > start + 1)
                return reference.Substring(start + 1, end - start - 1).Trim();
        }
        return "Online Paid";
    }

    private string FormatProductName(SaleItemDto item)
    {
        string nameStr = item.ProductName ?? "";
        string? colorInfo = item.SelectedColor;
        if (!string.IsNullOrEmpty(colorInfo) && colorInfo.StartsWith("PRICES:"))
            colorInfo = null;

        var vParts = new[] { colorInfo, item.SelectedSize }.Where(s => !string.IsNullOrEmpty(s)).ToList();
        var vInfo = string.Join(", ", vParts);

        if (_config.ShowProductVariants)
        {
            if (!string.IsNullOrEmpty(vInfo) && !nameStr.Contains(vInfo, StringComparison.OrdinalIgnoreCase))
            {
                nameStr = $"{nameStr} ({vInfo})";
            }
        }
        else
        {
            // If user unchecks Show Product Variants, strip variant details from receipt line item
            if (!string.IsNullOrEmpty(vInfo) && nameStr.EndsWith($"({vInfo})", StringComparison.OrdinalIgnoreCase))
            {
                nameStr = nameStr.Substring(0, nameStr.LastIndexOf($"({vInfo})", StringComparison.OrdinalIgnoreCase)).TrimEnd();
            }
            else if (!string.IsNullOrEmpty(item.SelectedSize) && nameStr.EndsWith($"({item.SelectedSize})", StringComparison.OrdinalIgnoreCase))
            {
                nameStr = nameStr.Substring(0, nameStr.LastIndexOf($"({item.SelectedSize})", StringComparison.OrdinalIgnoreCase)).TrimEnd();
            }
            else if (!string.IsNullOrEmpty(vInfo) && nameStr.Contains($"({vInfo})", StringComparison.OrdinalIgnoreCase))
            {
                nameStr = nameStr.Replace($"({vInfo})", "", StringComparison.OrdinalIgnoreCase).TrimEnd();
            }
            else if (!string.IsNullOrEmpty(item.SelectedSize) && nameStr.Contains($"({item.SelectedSize})", StringComparison.OrdinalIgnoreCase))
            {
                nameStr = nameStr.Replace($"({item.SelectedSize})", "", StringComparison.OrdinalIgnoreCase).TrimEnd();
            }
        }

        return nameStr;
    }
}
