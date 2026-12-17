using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Business.Services;
using SkiaSharp;
using Xunit;

namespace POSBilling.Tests;

public class BillImageImportTests
{
    [Fact]
    public void UrduRetailTranslator_NormalizesUrduDigitsAndTranslatesGarmentTerms()
    {
        Assert.Equal("4700", UrduRetailTranslator.NormalizeDigits("۴۷۰۰"));
        Assert.Equal("12", UrduRetailTranslator.NormalizeDigits("۱۲"));

        Assert.Equal("2602 Leather Jacket Black", UrduRetailTranslator.TranslateToEnglish("2602 لیدر جیکٹ بلیک"));
        Assert.Equal("VIP Camera Brown", UrduRetailTranslator.TranslateToEnglish("VIP کیمرہ براؤن"));
        Assert.Equal("Shoes", UrduRetailTranslator.InferCategory("Leather Shoes Brown"));
        Assert.Equal("Pair", UrduRetailTranslator.InferUnit("Leather Shoes Brown"));
        Assert.Equal("Jackets", UrduRetailTranslator.InferCategory("2602 Leather Jacket Black"));
        Assert.Equal("Pcs", UrduRetailTranslator.InferUnit("2602 Leather Jacket Black"));
    }

    [Fact]
    public void ParseOcrLines_MathCrossCheckAndUrduDigits_ExtractsAndRecoversAccurately()
    {
        var lines = new[]
        {
            "Al-Subhan Wholesale Jacket Center",
            "Bill No: 311   Date: 15/11/2026",
            "Product Name   Qty   Rate   Total",
            "1. K88  12  4700  56400",
            "2. 8652  16  4100  75200", // Misread 4100 should auto-recover to 75200 / 16 = 4700!
            "3. لیدر جیکٹ براؤن  ۵  ۴۷۰۰  ۲۳۵۰۰", // Urdu text + Urdu digits
            "4. K88  8  4700  37600", // Same name + same price -> merges stock 12 + 8 = 20!
            "Grand Total 192700"
        };

        var rows = BillImageImportService.ParseOcrLines(lines);

        Assert.Equal(3, rows.Count);

        var k88 = rows.First(r => r.Name == "K88");
        Assert.Equal(20, k88.Stock); // 12 + 8 merged
        Assert.Equal(4700m, k88.SheetPurchasePrice);
        Assert.Equal(2, k88.MergedCount);
        Assert.Contains("Verified", k88.StatusNote);

        var p8652 = rows.First(r => r.Name == "8652");
        Assert.Equal(16, p8652.Stock);
        Assert.Equal(4700m, p8652.SheetPurchasePrice); // Auto-recovered from 75200 / 16
        Assert.Contains("Auto-Recovered", p8652.StatusNote);

        var urduJacket = rows.First(r => r.Name.Contains("Leather Jacket Brown", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(5, urduJacket.Stock);
        Assert.Equal(4700m, urduJacket.SheetPurchasePrice);
        Assert.Equal("Jackets", urduJacket.CategoryName);
        Assert.Equal("Pcs", urduJacket.Unit);
        Assert.Contains("Original Urdu", urduJacket.Description);
    }

    [Fact]
    public void ExtractFromImage_EmbeddedTesseractOffline_ReadsBillImageEndToEnd()
    {
        string tempPng = Path.Combine(Path.GetTempPath(), $"wwm_bill_ocr_{Guid.NewGuid():N}.png");
        try
        {
            using (var bmp = new SKBitmap(1400, 600))
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(SKColors.White);
                using var paint = new SKPaint
                {
                    Color = SKColors.Black,
                    TextSize = 46f,
                    IsAntialias = true,
                    Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold)
                };

                canvas.DrawText("K88 Jacket      12      4700      56400", 60, 180, paint);
                canvas.DrawText("Oxford Shoes     5      3200      16000", 60, 300, paint);
                canvas.DrawText("Grand Total                       72000", 60, 440, paint);

                using var img = SKImage.FromBitmap(bmp);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(tempPng, data.ToArray());
            }

            var result = BillImageImportService.ExtractFromImage(tempPng, enableUrdu: true);
            Assert.NotNull(result);
            Assert.Contains("eng", result.LanguagesUsed);
            Assert.NotEmpty(result.Rows);

            var jacket = result.Rows.FirstOrDefault(r => r.Name.Contains("K88", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(jacket);
            Assert.Equal(12, jacket!.Stock);
            Assert.Equal(4700m, jacket.SheetPurchasePrice);
        }
        finally
        {
            if (File.Exists(tempPng)) File.Delete(tempPng);
        }
    }

    [Fact]
    public void AiBillScanner_ParseFreeVisionModelsFromCatalog_FiltersFreeImageTextModelsAndRanksRouterLast()
    {
        string catalog = """
        {"data":[
          {"id":"google/gemma-4-31b-it:free","pricing":{"prompt":"0","completion":"0"},"architecture":{"input_modalities":["text","image"],"output_modalities":["text"]}},
          {"id":"openrouter/free","pricing":{"prompt":"0","completion":"0"},"architecture":{"input_modalities":["text","image"],"output_modalities":["text"]}},
          {"id":"nvidia/nemotron-3-nano-omni-30b-a3b-reasoning:free","pricing":{"prompt":"0","completion":"0"},"architecture":{"input_modalities":["text","image"],"output_modalities":["text"]}},
          {"id":"google/lyria-3-pro-preview","pricing":{"prompt":"0","completion":"0"},"architecture":{"input_modalities":["text","image"],"output_modalities":["audio"]}},
          {"id":"openai/gpt-4o","pricing":{"prompt":"0.0000025","completion":"0.00001"},"architecture":{"input_modalities":["text","image"],"output_modalities":["text"]}},
          {"id":"meta/text-only:free","pricing":{"prompt":"0","completion":"0"},"architecture":{"input_modalities":["text"],"output_modalities":["text"]}}
        ]}
        """;

        var models = AiBillScannerService.ParseFreeVisionModelsFromCatalog(catalog);

        Assert.Equal(3, models.Count);
        Assert.Equal("google/gemma-4-31b-it:free", models[0]);
        Assert.Equal("openrouter/free", models[^1]);
        Assert.DoesNotContain("google/lyria-3-pro-preview", models);
        Assert.DoesNotContain("openai/gpt-4o", models);
        Assert.DoesNotContain("meta/text-only:free", models);
    }

    [Fact]
    public void AiBillScanner_ParseGeminiModelsFromCatalog_RanksFlashModelsFirstAndSkipsNonVisionModels()
    {
        string catalog = """
        {"models":[
          {"name":"models/gemini-2.5-flash","supportedGenerationMethods":["generateContent"]},
          {"name":"models/gemini-3.5-flash-lite","supportedGenerationMethods":["generateContent"]},
          {"name":"models/gemini-embedding-001","supportedGenerationMethods":["embedContent"]},
          {"name":"models/gemini-2.5-flash-preview-tts","supportedGenerationMethods":["generateContent"]}
        ]}
        """;

        var models = AiBillScannerService.ParseGeminiModelsFromCatalog(catalog);

        Assert.Equal(2, models.Count);
        Assert.Equal("gemini-3.5-flash-lite", models[0]);
        Assert.Equal("gemini-2.5-flash", models[1]);
    }

    [Fact]
    public void AiBillScanner_ParseAiJsonResponse_HandlesMarkdownFencesUrduAndDuplicateMerging()
    {
        string raw = """
        ```json
        {
          "items": [
            { "name": "8609", "stock": 8, "purchasePrice": 4700, "lineTotal": 37600, "category": "Jackets", "unit": "Pcs", "originalUrdu": "" },
            { "name": "2602 لیدر", "stock": 30, "purchasePrice": 5500, "lineTotal": 165000, "category": "Jackets", "unit": "Pcs", "originalUrdu": "2602 لیدر" },
            { "name": "8609", "stock": 4, "purchasePrice": 4700, "lineTotal": 18800, "category": "Jackets", "unit": "Pcs", "originalUrdu": "" }
          ]
        }
        ```
        """;

        var rows = AiBillScannerService.ParseAiJsonResponse(raw);
        Assert.Equal(2, rows.Count);

        var p8609 = rows.First(r => r.Name == "8609");
        Assert.Equal(12, p8609.Stock); // 8 + 4 merged
        Assert.Equal(4700m, p8609.SheetPurchasePrice);
        Assert.Equal(2, p8609.MergedCount);
        Assert.Contains("Verified", p8609.StatusNote);

        var p2602 = rows.First(r => r.Name == "2602 Leather");
        Assert.Equal(30, p2602.Stock);
        Assert.Equal(5500m, p2602.SheetPurchasePrice);
        Assert.Contains("Original Urdu: 2602 لیدر", p2602.Description);
    }

    private sealed class InMemorySettingService : ISettingService
    {
        private readonly Dictionary<string, string> _store = new(StringComparer.OrdinalIgnoreCase);
        public Task<string?> GetValueAsync(string key) => Task.FromResult(_store.TryGetValue(key, out var v) ? v : null);
        public Task SetValueAsync(string key, string value) { _store[key] = value; return Task.CompletedTask; }
        public Task<IEnumerable<SettingDto>> GetAllAsync() =>
            Task.FromResult<IEnumerable<SettingDto>>(_store.Select(kv => new SettingDto(kv.Key, kv.Value, null)).ToList());
    }

    [Fact]
    public async Task AiBillScanner_QuotaAndCooldown_TracksDailyRemainingAndResetsOnNewDay()
    {
        AiBillScannerService.ResetCooldownForTests();
        var settings = new InMemorySettingService();
        await AiBillScannerService.SaveSettingsAsync(settings, new AiBillScannerSettingsDto
        {
            Provider = "Gemini",
            ApiKey = "test-key",
            Model = "auto",
            DailyScanLimit = 2,
            CooldownSeconds = 10
        });

        var day1 = new DateTime(2026, 12, 17);
        var t0 = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

        var s0 = await AiBillScannerService.GetQuotaStatusAsync(settings, day1, t0);
        Assert.Equal(2, s0.DailyLimit);
        Assert.Equal(0, s0.UsedToday);
        Assert.Equal(2, s0.RemainingToday);

        await AiBillScannerService.EnsureCanScanAsync(settings, day1, t0);
        await AiBillScannerService.RecordSuccessfulScanAsync(settings, day1, t0);

        // Within 10s cooldown -> throws
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AiBillScannerService.EnsureCanScanAsync(settings, day1, t0.AddSeconds(3)));

        // After cooldown -> allowed for 2nd scan
        await AiBillScannerService.EnsureCanScanAsync(settings, day1, t0.AddSeconds(12));
        await AiBillScannerService.RecordSuccessfulScanAsync(settings, day1, t0.AddSeconds(12));

        var s2 = await AiBillScannerService.GetQuotaStatusAsync(settings, day1, t0.AddSeconds(30));
        Assert.Equal(2, s2.UsedToday);
        Assert.Equal(0, s2.RemainingToday);

        // Daily limit exhausted -> throws
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AiBillScannerService.EnsureCanScanAsync(settings, day1, t0.AddSeconds(30)));

        // Next day -> resets automatically to 2 remaining
        var day2 = day1.AddDays(1);
        var sNext = await AiBillScannerService.GetQuotaStatusAsync(settings, day2, t0.AddDays(1));
        Assert.Equal(0, sNext.UsedToday);
        Assert.Equal(2, sNext.RemainingToday);
        await AiBillScannerService.EnsureCanScanAsync(settings, day2, t0.AddDays(1));
    }
}
