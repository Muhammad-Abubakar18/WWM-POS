using System.Globalization;
using System.Text.RegularExpressions;
using POSBilling.Business.DTOs;
using SkiaSharp;
using Tesseract;

namespace POSBilling.Business.Services;

public record BillImageExtractionResult(
    List<ExcelProductImportRow> Rows,
    string RawOcrText,
    string LanguagesUsed,
    int MathVerifiedCount,
    int NeedsReviewCount
);

/// <summary>
/// 100% offline, zero-API, zero-extra-install handwritten &amp; printed bill extractor
/// powered by SkiaSharp image enhancement + embedded Tesseract 5 LSTM (eng + urd)
/// + UrduRetailTranslator + Qty x Rate = Total math verification.
/// </summary>
public static class BillImageImportService
{
    private static readonly string[] SkipLineKeywords =
    {
        "TOTAL", "GRAND TOTAL", "SUBTOTAL", "SUB TOTAL", "NET TOTAL",
        "BILL NO", "INVOICE", "DATE", "PHONE", "MOBILE", "WHATSAPP",
        "ADDRESS", "SUPPLIER", "SIGNATURE", "BALANCE", "CASH", "RECEIVED",
        "PARTICULARS", "DESCRIPTION", "PRODUCT NAME", "ITEM NAME", "UNIT PRICE",
        "AMOUNT", "QTY", "QUANTITY", "RATE", "SR NO", "S.NO", "SL NO",
        "THANK YOU", "WALK & WEAR"
    };

    public static string? ResolveTessDataDirectory(string? overrideDir = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideDir) && Directory.Exists(overrideDir))
            return overrideDir;

        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "tessdata"),
            Path.Combine(Directory.GetCurrentDirectory(), "tessdata"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "tessdata")
        };

        foreach (var dir in candidates)
        {
            if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "eng.traineddata")))
                return Path.GetFullPath(dir);
        }

        return null;
    }

    public static BillImageExtractionResult ExtractFromImage(
        string imagePath,
        bool enableUrdu = true,
        string? tessDataOverride = null)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            throw new FileNotFoundException("Selected bill image could not be found.", imagePath);

        string tessDataDir = ResolveTessDataDirectory(tessDataOverride)
            ?? throw new DirectoryNotFoundException(
                "Offline OCR language data ('tessdata/eng.traineddata') was not found in the application folder.");

        bool hasUrdu = enableUrdu && File.Exists(Path.Combine(tessDataDir, "urd.traineddata"));
        string languages = hasUrdu ? "eng+urd" : "eng";

        byte[] enhancedPng = PreprocessImageForOcr(imagePath);

        string rawText;
        using (var engine = new TesseractEngine(tessDataDir, languages, EngineMode.LstmOnly))
        {
            engine.SetVariable("preserve_interword_spaces", "1");
            using var pix = Pix.LoadFromMemory(enhancedPng);
            using var page = engine.Process(pix, PageSegMode.Auto);
            rawText = page.GetText() ?? string.Empty;
        }

        var lines = rawText
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        var parsedRows = ParseOcrLines(lines);
        int verified = parsedRows.Count(r => r.StatusNote?.Contains("Verified", StringComparison.OrdinalIgnoreCase) == true);
        int review = parsedRows.Count(r => r.StatusNote?.Contains("Check", StringComparison.OrdinalIgnoreCase) == true);

        return new BillImageExtractionResult(parsedRows, rawText, languages, verified, review);
    }

    public static byte[] PreprocessImageForOcr(string imagePath)
    {
        using var original = SKBitmap.Decode(imagePath)
            ?? throw new InvalidOperationException("Unable to decode the selected image file.");

        // Upscale smaller phone photos so handwritten strokes are clearer for LSTM OCR
        int targetW = original.Width;
        int targetH = original.Height;
        if (targetW < 1400)
        {
            float scale = Math.Min(2.5f, 1600f / Math.Max(1, targetW));
            targetW = (int)Math.Round(targetW * scale);
            targetH = (int)Math.Round(targetH * scale);
        }
        else if (targetW > 3000)
        {
            float scale = 2400f / targetW;
            targetW = (int)Math.Round(targetW * scale);
            targetH = (int)Math.Round(targetH * scale);
        }

        using var resized = (targetW != original.Width || targetH != original.Height)
            ? original.Resize(new SKImageInfo(targetW, targetH), SKFilterQuality.High)
            : original.Copy();

        using var gray = new SKBitmap(resized.Width, resized.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);

        // Compute luminance histogram for robust contrast stretching (5th to 95th percentile)
        int[] hist = new int[256];
        int totalPixels = resized.Width * resized.Height;
        var srcPixels = resized.Pixels;
        byte[] luma = new byte[totalPixels];

        for (int i = 0; i < totalPixels; i++)
        {
            var c = srcPixels[i];
            byte y = (byte)Math.Clamp((int)(0.299f * c.Red + 0.587f * c.Green + 0.114f * c.Blue), 0, 255);
            luma[i] = y;
            hist[y]++;
        }

        int lowCut = (int)(totalPixels * 0.04);
        int highCut = (int)(totalPixels * 0.96);
        int acc = 0, minL = 0, maxL = 255;
        for (int v = 0; v < 256; v++)
        {
            acc += hist[v];
            if (acc >= lowCut) { minL = v; break; }
        }
        acc = 0;
        for (int v = 0; v < 256; v++)
        {
            acc += hist[v];
            if (acc >= highCut) { maxL = v; break; }
        }
        if (maxL <= minL + 10) { minL = 0; maxL = 255; }

        float range = maxL - minL;
        var dstPixels = new SKColor[totalPixels];
        for (int i = 0; i < totalPixels; i++)
        {
            float norm = (luma[i] - minL) / range;
            // Gentle S-curve contrast boost so pen strokes darken while paper whitens
            norm = Math.Clamp(norm, 0f, 1f);
            float boosted = norm < 0.55f ? norm * 0.85f : Math.Min(1f, 0.55f * 0.85f + (norm - 0.55f) * 1.25f);
            byte val = (byte)Math.Clamp((int)Math.Round(boosted * 255f), 0, 255);
            dstPixels[i] = new SKColor(val, val, val, 255);
        }
        gray.Pixels = dstPixels;

        using var image = SKImage.FromBitmap(gray);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public static List<ExcelProductImportRow> ParseOcrLines(IEnumerable<string> rawLines)
    {
        var rows = new List<ExcelProductImportRow>();
        int lineNum = 0;

        foreach (var rawLine in rawLines)
        {
            lineNum++;
            if (string.IsNullOrWhiteSpace(rawLine))
                continue;

            string normalized = UrduRetailTranslator.NormalizeDigits(rawLine).Trim();
            string translatedFull = UrduRetailTranslator.TranslateToEnglish(normalized);

            if (IsHeaderOrFooterLine(translatedFull))
                continue;

            // Clean common OCR noise separators
            string cleaned = Regex.Replace(normalized, @"[|¦_=~]+", " ");
            cleaned = Regex.Replace(cleaned, @"\b(PKR|Rs\.?|Rs)\b", " ", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();

            var tokens = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 2)
                continue;

            // Strip optional leading serial number like "1.", "2)", "01"
            int startIdx = 0;
            if (Regex.IsMatch(tokens[0], @"^\d{1,2}[\.\)\-:]$"))
                startIdx = 1;

            // Scan trailing numeric tokens from right to left (up to 3: Qty, Rate, Total)
            var trailingNumbers = new List<decimal>();
            int lastTextIdx = tokens.Length - 1;

            while (lastTextIdx >= startIdx && trailingNumbers.Count < 3)
            {
                string tok = tokens[lastTextIdx].Trim(',', ';', ':', '.', '-', 'x', 'X', '*', '×', '=');
                if (TryParseNumberToken(tok, out decimal numVal))
                {
                    trailingNumbers.Insert(0, numVal);
                    lastTextIdx--;
                }
                else if (tokens[lastTextIdx] is "x" or "X" or "*" or "×" or "=" or "@" or "/-")
                {
                    lastTextIdx--;
                }
                else
                {
                    break;
                }
            }

            if (trailingNumbers.Count == 0 || lastTextIdx < startIdx)
                continue;

            string rawName = string.Join(" ", tokens.Skip(startIdx).Take(lastTextIdx - startIdx + 1)).Trim(' ', '-', '.', ':', ',', '|');
            if (string.IsNullOrWhiteSpace(rawName) || rawName.Length < 2)
                continue;

            string translatedName = UrduRetailTranslator.TranslateToEnglish(rawName);
            if (string.IsNullOrWhiteSpace(translatedName) || IsHeaderOrFooterLine(translatedName))
                continue;

            var (stock, unitPrice, statusNote) = ResolveQtyAndPrice(trailingNumbers);
            if (unitPrice <= 0m)
                continue;

            string? originalUrduNote = UrduRetailTranslator.ContainsUrduScript(rawName)
                ? $"Original Urdu: {rawName}"
                : null;

            rows.Add(new ExcelProductImportRow
            {
                RowNumber = lineNum,
                Name = translatedName,
                CategoryName = UrduRetailTranslator.InferCategory(translatedName),
                Unit = UrduRetailTranslator.InferUnit(translatedName),
                SheetPurchasePrice = unitPrice,
                Stock = stock,
                MinimumStock = 5,
                Description = originalUrduNote,
                StatusNote = statusNote
            });
        }

        return ExcelProductImportService.ConsolidateDuplicateRows(rows);
    }

    private static (int Stock, decimal UnitPrice, string StatusNote) ResolveQtyAndPrice(List<decimal> nums)
    {
        if (nums.Count >= 3)
        {
            decimal a = nums[0];
            decimal b = nums[1];
            decimal c = nums[2];

            // Case 1: Exact match a * b == c
            if (a > 0 && b > 0 && Math.Abs(a * b - c) <= Math.Max(1m, c * 0.005m))
            {
                return PickQtyAndRate(a, b, "✓ Math Verified");
            }

            // Case 2: Total c is accurate, try recovering Rate = c / Qty (if a is small integer qty)
            if (a >= 1 && a <= 500 && a % 1 == 0 && c > a)
            {
                decimal derivedRate = c / a;
                if (derivedRate % 1 == 0 && derivedRate >= 50m)
                    return ((int)a, derivedRate, "✓ Auto-Recovered (Total÷Qty)");
            }

            // Case 3: Total c is accurate, try recovering Qty = c / Rate (if b is rate)
            if (b >= 50m && c >= b && (c / b) % 1 == 0 && (c / b) <= 500)
            {
                return ((int)(c / b), b, "✓ Auto-Recovered (Total÷Rate)");
            }

            return PickQtyAndRate(a, b, "⚠ Check Qty/Price");
        }

        if (nums.Count == 2)
        {
            return PickQtyAndRate(nums[0], nums[1], "⚠ Check Bill");
        }

        // Single number -> assume Purchase Price with Qty 1
        return (1, nums[0], "⚠ Check Qty");
    }

    private static (int Stock, decimal UnitPrice, string StatusNote) PickQtyAndRate(decimal first, decimal second, string note)
    {
        // Typical wholesale bill: Qty is smaller integer (1..500), Rate is larger (>= 50)
        bool firstLooksQty = first >= 1 && first <= 500 && first % 1 == 0;
        bool secondLooksQty = second >= 1 && second <= 500 && second % 1 == 0;

        if (firstLooksQty && (!secondLooksQty || second >= first))
            return ((int)first, second, note);

        if (secondLooksQty && first > second)
            return ((int)second, first, note);

        return ((int)Math.Max(1, Math.Round(first)), second, note);
    }

    private static bool IsHeaderOrFooterLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return true;

        string upper = text.Trim().ToUpperInvariant();
        if (upper.Length <= 2)
            return true;

        foreach (var kw in SkipLineKeywords)
        {
            if (upper == kw || upper.StartsWith(kw + " ") || upper.StartsWith(kw + ":") || upper.Contains("GRAND TOTAL"))
                return true;
        }
        return false;
    }

    private static bool TryParseNumberToken(string token, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        string cleaned = token.Replace(",", "").Replace("/-", "").Trim();
        if (cleaned.Length == 0)
            return false;

        // Avoid treating alphanumeric model codes like "K88" as numbers
        if (cleaned.Any(c => char.IsLetter(c)))
            return false;

        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out value) && value >= 0m;
    }
}
