using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;

namespace POSBilling.Desktop.Printing;

public class LabelPrinter
{
    private readonly LabelPrintRequestDto _request;
    private readonly IBarcodeGeneratorService _barcodeService;
    private readonly List<LabelPrintItemDto> _expandedQueue = new();
    private int _currentIndex;

    public LabelPrinter(LabelPrintRequestDto request, IBarcodeGeneratorService barcodeService)
    {
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _barcodeService = barcodeService ?? throw new ArgumentNullException(nameof(barcodeService));

        foreach (var item in _request.Items.Where(i => i.IsSelected && i.PrintQuantity > 0 && !string.IsNullOrWhiteSpace(i.Code)))
        {
            for (int q = 0; q < item.PrintQuantity; q++)
            {
                _expandedQueue.Add(item);
            }
        }
    }

    public int TotalLabels => _expandedQueue.Count;

    public void Print(bool preview = false)
    {
        if (_expandedQueue.Count == 0)
        {
            MessageBox.Show("No labels queued for printing. Ensure at least one item has a code and quantity > 0.",
                "Label Printing", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (PrinterSettings.InstalledPrinters.Count == 0 && !preview)
        {
            MessageBox.Show("No printers are installed on this system.",
                "Print Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _currentIndex = 0;
        using var pd = CreatePrintDocument();

        if (!pd.PrinterSettings.IsValid)
        {
            MessageBox.Show($"Selected printer '{pd.PrinterSettings.PrinterName}' is not valid or unavailable.",
                "Print Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (preview)
        {
            using var previewDialog = new PrintPreviewDialog
            {
                Document = pd,
                Width = 780,
                Height = 640,
                StartPosition = FormStartPosition.CenterScreen,
                ShowIcon = false,
                Text = $"Label Print Preview ({_expandedQueue.Count} sticker(s)) — Press Enter to Print"
            };
            POSBilling.Desktop.Helpers.ReceiptPrinter.ConfigurePrintPreview(previewDialog, pd, 1.5);
            previewDialog.ShowDialog();
        }
        else
        {
            try
            {
                pd.Print();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error printing labels: {ex.Message}",
                    "Print Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    public Bitmap RenderPreviewBitmap(LabelPrintItemDto item, int scale = 3)
    {
        int wUnits = MmToHundredthsOfInch(_request.Settings.WidthMm);
        int hUnits = MmToHundredthsOfInch(_request.Settings.HeightMm);

        int bmpW = Math.Max(150, wUnits * scale);
        int bmpH = Math.Max(90, hUnits * scale);

        // Keep standard 100 DPI (matching PrintDocument's 1/100 inch Display unit) and scale via transform
        // so Point fonts render at exact proportional size without GDI+ DPI blow-up.
        var bmp = new Bitmap(bmpW, bmpH);
        bmp.SetResolution(100f, 100f);

        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        g.PageUnit = GraphicsUnit.Display;
        g.ScaleTransform(scale, scale);

        var bounds = new RectangleF(4f, 3f, wUnits - 8f, hUnits - 6f);
        DrawLabel(g, item, bounds);
        return bmp;
    }

    private PrintDocument CreatePrintDocument()
    {
        var pd = new PrintDocument();

        if (!string.IsNullOrWhiteSpace(_request.Settings.PrinterName))
        {
            pd.PrinterSettings.PrinterName = _request.Settings.PrinterName;
        }

        int widthHundredths = MmToHundredthsOfInch(_request.Settings.WidthMm);
        int heightHundredths = MmToHundredthsOfInch(_request.Settings.HeightMm);

        // Match an existing driver PaperSize if one is within ~3mm (12 hundredths of an inch)
        // because some 80c / thermal drivers reject arbitrary custom PaperSize objects.
        PaperSize? matchedPaper = null;
        try
        {
            foreach (PaperSize ps in pd.PrinterSettings.PaperSizes)
            {
                if (Math.Abs(ps.Width - widthHundredths) <= 12 && Math.Abs(ps.Height - heightHundredths) <= 12)
                {
                    matchedPaper = ps;
                    break;
                }
            }
        }
        catch { /* Some drivers throw when enumerating PaperSizes */ }

        pd.OriginAtMargins = false;
        pd.DefaultPageSettings.Margins = new Margins(2, 2, 2, 2);
        pd.DefaultPageSettings.PaperSize = matchedPaper ?? new PaperSize("Custom", widthHundredths, heightHundredths);

        pd.PrintPage += Pd_PrintPage;
        return pd;
    }

    private void Pd_PrintPage(object sender, PrintPageEventArgs e)
    {
        if (e.Graphics == null || _currentIndex >= _expandedQueue.Count)
        {
            e.HasMorePages = false;
            return;
        }

        var item = _expandedQueue[_currentIndex];

        // Always draw strictly within the configured sticker dimensions (mm),
        // keeping a ~2mm safety margin at top/bottom for die-cut sticker gaps.
        float wUnits = MmToHundredthsOfInch(_request.Settings.WidthMm);
        float hUnits = MmToHundredthsOfInch(_request.Settings.HeightMm);
        float offX = MmToHundredthsOfInchSigned(_request.Settings.OffsetXmm);
        float offY = MmToHundredthsOfInchSigned(_request.Settings.OffsetYmm);
        var bounds = new RectangleF(4f + offX, 2f + offY, Math.Max(40f, wUnits - 8f), Math.Max(30f, hUnits - 8f));

        DrawLabel(e.Graphics, item, bounds);

        _currentIndex++;
        e.HasMorePages = _currentIndex < _expandedQueue.Count;
    }

    private void DrawLabel(Graphics g, LabelPrintItemDto item, RectangleF bounds)
    {
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        string title = string.IsNullOrWhiteSpace(item.VariantLabel)
            ? item.ProductName
            : $"{item.ProductName} ({item.VariantLabel})";

        string priceText = $"{_request.Currency} {item.SellingPrice:N0}";

        if (_request.CodeType == BarcodeCodeType.QrCode)
        {
            DrawQrLabel(g, item, title, priceText, bounds);
        }
        else
        {
            DrawBarcodeLabel(g, item, title, priceText, bounds);
        }
    }

    private void DrawBarcodeLabel(Graphics g, LabelPrintItemDto item, string title, string priceText, RectangleF bounds)
    {
        float y = bounds.Top;
        float x = bounds.Left;
        float w = bounds.Width;

        float productPt = Math.Clamp(_request.Settings.ProductFontSize, 4.5f, 16.0f);
        float pricePt = Math.Clamp(_request.Settings.PriceFontSize, 4.5f, 16.0f);
        float storePt = Math.Max(4.5f, productPt - 1.0f);
        float codePt = Math.Max(4.5f, Math.Min(6.5f, productPt - 0.8f));
        float codeScale = Math.Clamp(_request.Settings.CodeSizePercent, 40, 100) / 100f;

        using var storeFont = new Font("Segoe UI", storePt, FontStyle.Bold, GraphicsUnit.Point);
        using var titleFont = new Font("Segoe UI", productPt, FontStyle.Bold, GraphicsUnit.Point);
        using var codeFont = new Font("Consolas", codePt, FontStyle.Regular, GraphicsUnit.Point);
        using var priceFont = new Font("Segoe UI", pricePt, FontStyle.Bold, GraphicsUnit.Point);

        var centerFmt = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Near,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        if (_request.Settings.ShowStoreName && !string.IsNullOrWhiteSpace(_request.StoreName))
        {
            float storeH = g.MeasureString(_request.StoreName, storeFont, (int)w, centerFmt).Height;
            g.DrawString(_request.StoreName, storeFont, Brushes.DimGray, new RectangleF(x, y, w, storeH), centerFmt);
            y += storeH;
        }

        float titleH = g.MeasureString(title, titleFont, (int)w, centerFmt).Height;
        g.DrawString(title, titleFont, Brushes.Black, new RectangleF(x, y, w, titleH), centerFmt);
        y += titleH + 1f;

        float codeH = g.MeasureString(item.Code, codeFont, (int)w, centerFmt).Height;
        float priceH = _request.Settings.ShowPrice ? g.MeasureString(priceText, priceFont, (int)w, centerFmt).Height : 0f;
        float bottomReserved = codeH + priceH + 2f;

        float availH = Math.Max(14f, (bounds.Bottom - y) - bottomReserved);
        float barcodeH = Math.Max(12f, availH * codeScale);
        float barcodeW = Math.Max(40f, (w - 6f) * codeScale);
        float barcodeX = x + ((w - barcodeW) / 2f);
        float barcodeY = y + Math.Max(0f, (availH - barcodeH) / 2f);

        int genW = Math.Max(220, (int)(barcodeW * 3));
        int genH = Math.Max(70, (int)(barcodeH * 3));
        byte[] pngBytes = _barcodeService.GenerateCodePngBytes(item.Code, BarcodeCodeType.Barcode128, genW, genH);

        using (var ms = new MemoryStream(pngBytes))
        using (var codeImg = Image.FromStream(ms))
        {
            var prevInterp = g.InterpolationMode;
            var prevOffset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            g.DrawImage(codeImg, new RectangleF(barcodeX, barcodeY, barcodeW, barcodeH));

            g.InterpolationMode = prevInterp;
            g.PixelOffsetMode = prevOffset;
        }

        y += availH + 1f;
        g.DrawString(item.Code, codeFont, Brushes.Black, new RectangleF(x, y, w, codeH), centerFmt);
        y += codeH;

        if (_request.Settings.ShowPrice)
        {
            DrawPriceLine(g, item, priceFont, new RectangleF(x, y, w, priceH), centered: true);
        }
    }

    private void DrawQrLabel(Graphics g, LabelPrintItemDto item, string title, string priceText, RectangleF bounds)
    {
        float x = bounds.Left;
        float y = bounds.Top;
        float w = bounds.Width;
        float h = bounds.Height;

        float productPt = Math.Clamp(_request.Settings.ProductFontSize, 4.5f, 16.0f);
        float pricePt = Math.Clamp(_request.Settings.PriceFontSize, 4.5f, 16.0f);
        float storePt = Math.Max(4.5f, productPt - 1.0f);
        float codePt = Math.Max(4.5f, Math.Min(6.5f, productPt - 0.8f));
        float codeScale = Math.Clamp(_request.Settings.CodeSizePercent, 40, 100) / 100f;

        float maxQrSize = Math.Min(h - 2f, w * 0.44f);
        float qrSize = Math.Max(20f, maxQrSize * codeScale);

        int genSize = Math.Max(160, (int)(qrSize * 3));
        byte[] pngBytes = _barcodeService.GenerateCodePngBytes(item.Code, BarcodeCodeType.QrCode, genSize, genSize);

        float qrY = y + Math.Max(0f, (h - qrSize) / 2f);
        using (var ms = new MemoryStream(pngBytes))
        using (var qrImg = Image.FromStream(ms))
        {
            var prevInterp = g.InterpolationMode;
            var prevOffset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            g.DrawImage(qrImg, new RectangleF(x, qrY, qrSize, qrSize));

            g.InterpolationMode = prevInterp;
            g.PixelOffsetMode = prevOffset;
        }

        float textX = x + qrSize + 5f;
        float textW = Math.Max(30f, w - qrSize - 5f);
        float textY = y + 1f;

        using var storeFont = new Font("Segoe UI", storePt, FontStyle.Bold, GraphicsUnit.Point);
        using var titleFont = new Font("Segoe UI", productPt, FontStyle.Bold, GraphicsUnit.Point);
        using var priceFont = new Font("Segoe UI", pricePt, FontStyle.Bold, GraphicsUnit.Point);
        using var codeFont = new Font("Consolas", codePt, FontStyle.Regular, GraphicsUnit.Point);

        var leftWrapFmt = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Near,
            Trimming = StringTrimming.EllipsisCharacter
        };
        var leftNoWrapFmt = new StringFormat(leftWrapFmt) { FormatFlags = StringFormatFlags.NoWrap };

        if (_request.Settings.ShowStoreName && !string.IsNullOrWhiteSpace(_request.StoreName))
        {
            float sh = g.MeasureString(_request.StoreName, storeFont, (int)textW, leftNoWrapFmt).Height;
            g.DrawString(_request.StoreName, storeFont, Brushes.DimGray, new RectangleF(textX, textY, textW, sh), leftNoWrapFmt);
            textY += sh + 1f;
        }

        float maxTitleH = Math.Max(12f, h * 0.45f);
        float measuredTitleH = g.MeasureString(title, titleFont, (int)textW, leftWrapFmt).Height;
        float actualTitleH = Math.Min(maxTitleH, measuredTitleH);
        g.DrawString(title, titleFont, Brushes.Black, new RectangleF(textX, textY, textW, actualTitleH), leftWrapFmt);
        textY += actualTitleH + 2f;

        if (_request.Settings.ShowPrice)
        {
            float ph = g.MeasureString(priceText, priceFont, (int)textW, leftNoWrapFmt).Height;
            DrawPriceLine(g, item, priceFont, new RectangleF(textX, textY, textW, ph), centered: false);
            textY += ph + 1f;
        }

        if (textY < bounds.Bottom - 6f)
        {
            float ch = g.MeasureString(item.Code, codeFont, (int)textW, leftNoWrapFmt).Height;
            g.DrawString(item.Code, codeFont, Brushes.DimGray, new RectangleF(textX, textY, textW, ch), leftNoWrapFmt);
        }
    }

    private void DrawPriceLine(Graphics g, LabelPrintItemDto item, Font priceFont, RectangleF rect, bool centered)
    {
        bool hasDiscount = _request.Settings.ShowDiscountedPrice
            && item.DiscountedPrice.HasValue
            && item.DiscountedPrice.Value > 0
            && item.DiscountedPrice.Value < item.SellingPrice;

        if (!hasDiscount)
        {
            var fmt = new StringFormat
            {
                Alignment = centered ? StringAlignment.Center : StringAlignment.Near,
                LineAlignment = StringAlignment.Near,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };
            g.DrawString($"{_request.Currency} {item.SellingPrice:N0}", priceFont, Brushes.Black, rect, fmt);
            return;
        }

        using var oldFont = new Font(priceFont.FontFamily, Math.Max(4.5f, priceFont.Size * 0.85f), FontStyle.Regular, GraphicsUnit.Point);
        string oldText = $"{_request.Currency} {item.SellingPrice:N0}";
        string newText = $"{_request.Currency} {item.DiscountedPrice!.Value:N0}";
        float gap = 5f;

        var measFmt = StringFormat.GenericTypographic;
        SizeF oldSize = g.MeasureString(oldText, oldFont, 500, measFmt);
        SizeF newSize = g.MeasureString(newText, priceFont, 500, measFmt);

        // If full currency on both exceeds available width (e.g. narrow QR side column), omit currency on the crossed-out price
        if (oldSize.Width + gap + newSize.Width > rect.Width)
        {
            oldText = $"{item.SellingPrice:N0}";
            oldSize = g.MeasureString(oldText, oldFont, 500, measFmt);
        }

        float totalW = oldSize.Width + gap + newSize.Width;
        float startX = centered
            ? rect.Left + Math.Max(0f, (rect.Width - totalW) / 2f)
            : rect.Left;

        float oldY = rect.Top + Math.Max(0f, (rect.Height - oldSize.Height) / 2f);
        float newY = rect.Top + Math.Max(0f, (rect.Height - newSize.Height) / 2f);

        g.DrawString(oldText, oldFont, Brushes.DimGray, new PointF(startX, oldY), measFmt);

        // Crisp diagonal cut line from bottom-left to top-right across the original price
        using var cutPen = new Pen(Color.Black, 1.1f);
        g.DrawLine(cutPen,
            startX - 1f, oldY + oldSize.Height - 1.5f,
            startX + oldSize.Width + 1f, oldY + 1.5f);

        g.DrawString(newText, priceFont, Brushes.Black, new PointF(startX + oldSize.Width + gap, newY), measFmt);
    }

    private static int MmToHundredthsOfInch(int mm)
    {
        return Math.Max(40, (int)Math.Round((mm / 25.4) * 100.0));
    }

    private static float MmToHundredthsOfInchSigned(float mm)
    {
        return (float)((mm / 25.4) * 100.0);
    }
}
