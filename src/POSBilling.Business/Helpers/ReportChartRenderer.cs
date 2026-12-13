using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using POSBilling.Business.DTOs;
using SkiaSharp;

namespace POSBilling.Business.Helpers;

public static class ReportChartRenderer
{
    private static readonly SKColor BgColor = SKColor.Parse("#FFFFFF");
    private static readonly SKColor GridColor = SKColor.Parse("#E2E8F0");
    private static readonly SKColor TextPrimary = SKColor.Parse("#1F2A44");
    private static readonly SKColor TextSecondary = SKColor.Parse("#526075");
    private static readonly SKColor PrimaryBlue = SKColor.Parse("#1F2A44");
    private static readonly SKColor AccentGreen = SKColor.Parse("#D8C5A5");
    private static readonly SKColor AccentOrange = SKColor.Parse("#B49A72");
    private static readonly SKColor AccentPurple = SKColor.Parse("#526075");

    /// <summary>
    /// Generates a high-resolution trend chart (Sales vs Profit) as PNG bytes.
    /// </summary>
    public static byte[] RenderTrendChart(List<ReportDailyTrendDto> trends, int width = 1100, int height = 360)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(BgColor);

        if (trends == null || trends.Count == 0)
        {
            DrawEmptyMessage(canvas, width, height, "No sales or profit data recorded for this period.");
            return EncodeToPng(surface);
        }

        float padLeft = 80, padRight = 40, padTop = 60, padBottom = 60;
        float chartW = width - padLeft - padRight;
        float chartH = height - padTop - padBottom;

        decimal maxVal = Math.Max(100, trends.Max(t => Math.Max(t.Sales, Math.Max(0, t.NetProfit))));
        maxVal = (decimal)Math.Ceiling((double)maxVal * 1.15); // Add headroom

        // Draw Title & Legend
        using var titlePaint = new SKPaint
        {
            Color = TextPrimary,
            TextSize = 22,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold)
        };
        canvas.DrawText("📈 Sales & Net Profit Daily Trend", padLeft, 34, titlePaint);

        DrawLegendItem(canvas, width - 260, 24, "Total Sales", PrimaryBlue);
        DrawLegendItem(canvas, width - 120, 24, "Net Profit", AccentGreen);

        // Draw Y Axis Gridlines & Labels
        int yDivisions = 4;
        using var gridPaint = new SKPaint { Color = GridColor, StrokeWidth = 1, IsAntialias = true };
        using var yLabelPaint = new SKPaint { Color = TextSecondary, TextSize = 13, IsAntialias = true, TextAlign = SKTextAlign.Right };

        for (int i = 0; i <= yDivisions; i++)
        {
            float y = padTop + chartH - (i * chartH / yDivisions);
            decimal val = (maxVal * i) / yDivisions;
            canvas.DrawLine(padLeft, y, padLeft + chartW, y, gridPaint);
            canvas.DrawText(FormatCompactCurrency(val), padLeft - 10, y + 5, yLabelPaint);
        }

        // Draw Bars & Line
        int count = trends.Count;
        float groupWidth = chartW / count;
        float barWidth = Math.Min(32, groupWidth * 0.45f);

        using var barPaint = new SKPaint { Color = PrimaryBlue, IsAntialias = true };
        using var linePaint = new SKPaint { Color = AccentGreen, StrokeWidth = 3.5f, IsAntialias = true, StrokeCap = SKStrokeCap.Round };
        using var dotPaint = new SKPaint { Color = AccentGreen, IsAntialias = true };
        using var dotInnerPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var xLabelPaint = new SKPaint { Color = TextSecondary, TextSize = 12, IsAntialias = true, TextAlign = SKTextAlign.Center };

        var profitPoints = new List<SKPoint>();

        for (int i = 0; i < count; i++)
        {
            var item = trends[i];
            float cx = padLeft + (i + 0.5f) * groupWidth;

            // Sales Bar
            float barH = (float)((double)item.Sales / (double)maxVal * chartH);
            float barTop = padTop + chartH - barH;
            var barRect = new SKRoundRect(new SKRect(cx - barWidth - 2, barTop, cx - 2, padTop + chartH), 4, 4);
            canvas.DrawRoundRect(barRect, barPaint);

            // Profit Point
            float profitH = (float)((double)Math.Max(0, item.NetProfit) / (double)maxVal * chartH);
            float profitY = padTop + chartH - profitH;
            profitPoints.Add(new SKPoint(cx, profitY));

            // X-Axis Date label (sparse if too many items)
            if (count <= 14 || i % Math.Max(1, count / 10) == 0)
            {
                string dateStr = item.Date.ToString("dd MMM");
                canvas.DrawText(dateStr, cx, padTop + chartH + 22, xLabelPaint);
            }
        }

        // Connect Profit Line
        if (profitPoints.Count > 1)
        {
            using var path = new SKPath();
            path.MoveTo(profitPoints[0]);
            for (int i = 1; i < profitPoints.Count; i++)
            {
                path.LineTo(profitPoints[i]);
            }
            canvas.DrawPath(path, linePaint);
        }

        // Draw Profit Dots
        foreach (var pt in profitPoints)
        {
            canvas.DrawCircle(pt.X, pt.Y, 5, dotPaint);
            canvas.DrawCircle(pt.X, pt.Y, 2.5f, dotInnerPaint);
        }

        return EncodeToPng(surface);
    }

    /// <summary>
    /// Generates a comparison chart for Salesmen performance.
    /// </summary>
    public static byte[] RenderSalesmenChart(List<SalesmanPerformanceReportDto> salesmen, int width = 1100, int height = 300)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(BgColor);

        if (salesmen == null || salesmen.Count == 0)
        {
            DrawEmptyMessage(canvas, width, height, "No salesmen sales recorded for this period.");
            return EncodeToPng(surface);
        }

        float padLeft = 140, padRight = 40, padTop = 50, padBottom = 40;
        float chartW = width - padLeft - padRight;
        float chartH = height - padTop - padBottom;

        decimal maxSales = Math.Max(100, salesmen.Max(s => s.TotalSalesAmount));
        maxSales = (decimal)Math.Ceiling((double)maxSales * 1.15);

        // Header Title
        using var titlePaint = new SKPaint { Color = TextPrimary, TextSize = 20, IsAntialias = true, Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) };
        canvas.DrawText("👥 Salesmen Sales & Volume Performance", padLeft, 30, titlePaint);

        var sorted = salesmen.OrderByDescending(s => s.TotalSalesAmount).Take(8).ToList();
        float rowHeight = chartH / sorted.Count;

        using var labelPaint = new SKPaint { Color = TextPrimary, TextSize = 14, IsAntialias = true, TextAlign = SKTextAlign.Right, Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) };
        using var barPaint = new SKPaint { Color = PrimaryBlue, IsAntialias = true };
        using var valuePaint = new SKPaint { Color = TextSecondary, TextSize = 13, IsAntialias = true };

        for (int i = 0; i < sorted.Count; i++)
        {
            var sm = sorted[i];
            float y = padTop + i * rowHeight + rowHeight * 0.2f;
            float h = rowHeight * 0.6f;
            float barLen = (float)((double)sm.TotalSalesAmount / (double)maxSales * chartW);

            // Name
            canvas.DrawText(sm.SalesmanName, padLeft - 14, y + h * 0.7f, labelPaint);

            // Bar
            var barRect = new SKRoundRect(new SKRect(padLeft, y, padLeft + Math.Max(6, barLen), y + h), 4, 4);
            canvas.DrawRoundRect(barRect, barPaint);

            // Value text
            string valText = $"{sm.TotalSalesAmount:N0} PKR  ({sm.TotalUnitsSold} units • {sm.InvoicesCount} orders)";
            canvas.DrawText(valText, padLeft + barLen + 10, y + h * 0.7f, valuePaint);
        }

        return EncodeToPng(surface);
    }

    /// <summary>
    /// Generates top selling products chart.
    /// </summary>
    public static byte[] RenderTopProductsChart(List<ReportTopProductDto> products, int width = 1100, int height = 280)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(BgColor);

        if (products == null || products.Count == 0)
        {
            DrawEmptyMessage(canvas, width, height, "No top products recorded for this period.");
            return EncodeToPng(surface);
        }

        float padLeft = 180, padRight = 40, padTop = 45, padBottom = 30;
        float chartW = width - padLeft - padRight;
        float chartH = height - padTop - padBottom;

        decimal maxRevenue = Math.Max(100, products.Max(p => p.Revenue));
        maxRevenue = (decimal)Math.Ceiling((double)maxRevenue * 1.15);

        using var titlePaint = new SKPaint { Color = TextPrimary, TextSize = 20, IsAntialias = true, Typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) };
        canvas.DrawText("🏆 Top 5 Revenue Contributing Products", padLeft, 28, titlePaint);

        var top = products.Take(5).ToList();
        float rowHeight = chartH / top.Count;

        using var labelPaint = new SKPaint { Color = TextPrimary, TextSize = 13, IsAntialias = true, TextAlign = SKTextAlign.Right };
        using var barPaint = new SKPaint { Color = AccentPurple, IsAntialias = true };
        using var valuePaint = new SKPaint { Color = TextSecondary, TextSize = 12.5f, IsAntialias = true };

        for (int i = 0; i < top.Count; i++)
        {
            var p = top[i];
            float y = padTop + i * rowHeight + rowHeight * 0.2f;
            float h = rowHeight * 0.6f;
            float barLen = (float)((double)p.Revenue / (double)maxRevenue * chartW);

            string truncName = p.ProductName.Length > 20 ? p.ProductName[..18] + "…" : p.ProductName;
            canvas.DrawText(truncName, padLeft - 12, y + h * 0.7f, labelPaint);

            var barRect = new SKRoundRect(new SKRect(padLeft, y, padLeft + Math.Max(6, barLen), y + h), 4, 4);
            canvas.DrawRoundRect(barRect, barPaint);

            string valText = $"{p.Revenue:N0} PKR  ({p.UnitsSold} sold)";
            canvas.DrawText(valText, padLeft + barLen + 10, y + h * 0.7f, valuePaint);
        }

        return EncodeToPng(surface);
    }

    private static void DrawLegendItem(SKCanvas canvas, float x, float y, string label, SKColor color)
    {
        using var circlePaint = new SKPaint { Color = color, IsAntialias = true };
        using var textPaint = new SKPaint { Color = TextSecondary, TextSize = 13, IsAntialias = true };

        canvas.DrawCircle(x, y + 4, 5, circlePaint);
        canvas.DrawText(label, x + 12, y + 9, textPaint);
    }

    private static void DrawEmptyMessage(SKCanvas canvas, int width, int height, string message)
    {
        using var paint = new SKPaint
        {
            Color = TextSecondary,
            TextSize = 16,
            IsAntialias = true,
            TextAlign = SKTextAlign.Center
        };
        canvas.DrawText(message, width / 2f, height / 2f, paint);
    }

    private static string FormatCompactCurrency(decimal val)
    {
        if (val >= 1_000_000) return $"{val / 1_000_000:0.#}M";
        if (val >= 1_000) return $"{val / 1_000:0.#}k";
        return val.ToString("0");
    }

    private static byte[] EncodeToPng(SKSurface surface)
    {
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var ms = new MemoryStream();
        data.SaveTo(ms);
        return ms.ToArray();
    }
}
