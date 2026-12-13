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

        if (preview)
        {
            using var previewDialog = new PrintPreviewDialog
            {
                Document = pd,
                Width = 650,
                Height = 520,
                ShowIcon = false,
                Text = $"Label Print Preview ({_expandedQueue.Count} sticker(s))"
            };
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
        int wPx = Math.Max(120, MmToHundredthsOfInch(_request.Settings.WidthMm) * scale);
        int hPx = Math.Max(75, MmToHundredthsOfInch(_request.Settings.HeightMm) * scale);

        var bmp = new Bitmap(wPx, hPx);
        bmp.SetResolution(100 * scale, 100 * scale);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        g.PageUnit = GraphicsUnit.Pixel;

        var bounds = new RectangleF(4 * scale, 3 * scale, wPx - (8 * scale), hPx - (6 * scale));
        DrawLabel(g, item, bounds, scale);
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

        var paperSize = new PaperSize("POSLabel", widthHundredths, heightHundredths);
        pd.DefaultPageSettings.PaperSize = paperSize;
        pd.DefaultPageSettings.Margins = new Margins(4, 4, 3, 3);
        pd.PrinterSettings.DefaultPageSettings.PaperSize = paperSize;
        pd.PrinterSettings.DefaultPageSettings.Margins = new Margins(4, 4, 3, 3);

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
        float w = e.MarginBounds.Width > 0 ? e.MarginBounds.Width : MmToHundredthsOfInch(_request.Settings.WidthMm) - 8;
        float h = e.MarginBounds.Height > 0 ? e.MarginBounds.Height : MmToHundredthsOfInch(_request.Settings.HeightMm) - 6;
        var bounds = new RectangleF(e.MarginBounds.Left, e.MarginBounds.Top, w, h);

        DrawLabel(e.Graphics, item, bounds, scale: 1f);

        _currentIndex++;
        e.HasMorePages = _currentIndex < _expandedQueue.Count;
    }

    private void DrawLabel(Graphics g, LabelPrintItemDto item, RectangleF bounds, float scale)
    {
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        string title = string.IsNullOrWhiteSpace(item.VariantLabel)
            ? item.ProductName
            : $"{item.ProductName} ({item.VariantLabel})";

        string priceText = $"{_request.Currency} {item.SellingPrice:N0}";

        if (_request.CodeType == BarcodeCodeType.QrCode)
        {
            DrawQrLabel(g, item, title, priceText, bounds, scale);
        }
        else
        {
            DrawBarcodeLabel(g, item, title, priceText, bounds, scale);
        }
    }

    private void DrawBarcodeLabel(Graphics g, LabelPrintItemDto item, string title, string priceText, RectangleF bounds, float scale)
    {
        float y = bounds.Top;
        float x = bounds.Left;
        float w = bounds.Width;
        float h = bounds.Height;

        using var storeFont = new Font("Segoe UI", Math.Max(5.5f, 6.2f * scale), FontStyle.Bold, GraphicsUnit.Point);
        using var titleFont = new Font("Segoe UI", Math.Max(6.0f, 6.8f * scale), FontStyle.Bold, GraphicsUnit.Point);
        using var codeFont = new Font("Consolas", Math.Max(5.5f, 6.0f * scale), FontStyle.Regular, GraphicsUnit.Point);
        using var priceFont = new Font("Segoe UI", Math.Max(6.5f, 7.5f * scale), FontStyle.Bold, GraphicsUnit.Point);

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
            g.DrawString(_request.StoreName, storeFont, Brushes.Black, new RectangleF(x, y, w, storeH), centerFmt);
            y += storeH;
        }

        float titleH = g.MeasureString(title, titleFont, (int)w, centerFmt).Height;
        g.DrawString(title, titleFont, Brushes.Black, new RectangleF(x, y, w, titleH), centerFmt);
        y += titleH + (1f * scale);

        float bottomReserved = 0f;
        float codeH = g.MeasureString(item.Code, codeFont, (int)w, centerFmt).Height;
        float priceH = _request.Settings.ShowPrice ? g.MeasureString(priceText, priceFont, (int)w, centerFmt).Height : 0f;
        bottomReserved = codeH + priceH + (2f * scale);

        float barcodeH = Math.Max(18f * scale, (bounds.Bottom - y) - bottomReserved);
        float barcodeW = Math.Max(40f * scale, w - (4f * scale));

        int genW = Math.Max(180, (int)(barcodeW * 2));
        int genH = Math.Max(60, (int)(barcodeH * 2));
        byte[] pngBytes = _barcodeService.GenerateCodePngBytes(item.Code, BarcodeCodeType.Barcode128, genW, genH);

        using (var ms = new MemoryStream(pngBytes))
        using (var codeImg = Image.FromStream(ms))
        {
            var prevInterp = g.InterpolationMode;
            var prevOffset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            g.DrawImage(codeImg, new RectangleF(x + (2f * scale), y, barcodeW, barcodeH));

            g.InterpolationMode = prevInterp;
            g.PixelOffsetMode = prevOffset;
        }

        y += barcodeH + (1f * scale);
        g.DrawString(item.Code, codeFont, Brushes.Black, new RectangleF(x, y, w, codeH), centerFmt);
        y += codeH;

        if (_request.Settings.ShowPrice)
        {
            g.DrawString(priceText, priceFont, Brushes.Black, new RectangleF(x, y, w, priceH), centerFmt);
        }
    }

    private void DrawQrLabel(Graphics g, LabelPrintItemDto item, string title, string priceText, RectangleF bounds, float scale)
    {
        float x = bounds.Left;
        float y = bounds.Top;
        float w = bounds.Width;
        float h = bounds.Height;

        float qrSize = Math.Min(h - (2f * scale), w * 0.44f);
        qrSize = Math.Max(24f * scale, qrSize);

        int genSize = Math.Max(140, (int)(qrSize * 3));
        byte[] pngBytes = _barcodeService.GenerateCodePngBytes(item.Code, BarcodeCodeType.QrCode, genSize, genSize);

        float qrY = y + Math.Max(0, (h - qrSize) / 2f);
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

        float textX = x + qrSize + (4f * scale);
        float textW = Math.Max(30f * scale, w - qrSize - (4f * scale));
        float textY = y + (1f * scale);

        using var storeFont = new Font("Segoe UI", Math.Max(5.2f, 5.8f * scale), FontStyle.Bold, GraphicsUnit.Point);
        using var titleFont = new Font("Segoe UI", Math.Max(6.0f, 6.8f * scale), FontStyle.Bold, GraphicsUnit.Point);
        using var priceFont = new Font("Segoe UI", Math.Max(6.8f, 7.8f * scale), FontStyle.Bold, GraphicsUnit.Point);
        using var codeFont = new Font("Consolas", Math.Max(5.2f, 5.8f * scale), FontStyle.Regular, GraphicsUnit.Point);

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
            textY += sh + (1f * scale);
        }

        float maxTitleH = Math.Max(14f * scale, h * 0.45f);
        float measuredTitleH = g.MeasureString(title, titleFont, (int)textW, leftWrapFmt).Height;
        float actualTitleH = Math.Min(maxTitleH, measuredTitleH);
        g.DrawString(title, titleFont, Brushes.Black, new RectangleF(textX, textY, textW, actualTitleH), leftWrapFmt);
        textY += actualTitleH + (2f * scale);

        if (_request.Settings.ShowPrice)
        {
            float ph = g.MeasureString(priceText, priceFont, (int)textW, leftNoWrapFmt).Height;
            g.DrawString(priceText, priceFont, Brushes.Black, new RectangleF(textX, textY, textW, ph), leftNoWrapFmt);
            textY += ph + (1f * scale);
        }

        if (textY < bounds.Bottom - (6f * scale))
        {
            float ch = g.MeasureString(item.Code, codeFont, (int)textW, leftNoWrapFmt).Height;
            g.DrawString(item.Code, codeFont, Brushes.DimGray, new RectangleF(textX, textY, textW, ch), leftNoWrapFmt);
        }
    }

    private static int MmToHundredthsOfInch(int mm)
    {
        return Math.Max(40, (int)Math.Round((mm / 25.4) * 100.0));
    }
}
