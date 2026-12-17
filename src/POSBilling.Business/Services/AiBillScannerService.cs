using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using SkiaSharp;

namespace POSBilling.Business.Services;

public sealed class AiBillScannerSettingsDto
{
    public string Provider { get; set; } = "OpenRouter"; // "OpenRouter", "Gemini", "Offline"
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "auto";
    public int DailyScanLimit { get; set; } = 50; // 0 = Unlimited
    public int CooldownSeconds { get; set; } = 5;
}

public record AiBillQuotaStatus(
    int UsedToday,
    int DailyLimit,
    int RemainingToday,
    int CooldownRemainingSeconds
);

public static class AiBillScannerService
{
    public const string KeyProvider = "AiBillProvider";
    public const string KeyApiKey = "AiBillApiKey";
    public const string KeyModel = "AiBillModel";
    public const string KeyDailyLimit = "AiBillDailyLimit";
    public const string KeyCooldownSeconds = "AiBillCooldownSeconds";
    public const string KeyScanDate = "AiBillScanDate";
    public const string KeyScanCountToday = "AiBillScanCountToday";

    private static DateTime _lastAiScanUtc = DateTime.MinValue;

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(150)
    };

    /// <summary>Maximum time to wait for a single model before moving to the next one.</summary>
    private static readonly TimeSpan PerModelTimeout = TimeSpan.FromSeconds(45);

    /// <summary>
    /// Fallback list used only if the live OpenRouter model catalogue cannot be fetched.
    /// Normally the free vision models are discovered live from https://openrouter.ai/api/v1/models,
    /// so retired free models never break the scanner.
    /// </summary>
    public static readonly string[] OpenRouterFreeVisionModels =
    {
        "google/gemma-4-31b-it:free",
        "google/gemma-4-26b-a4b-it:free",
        "nvidia/nemotron-3.5-super-vl:free",
        "openrouter/free"
    };

    public static readonly string[] GeminiFallbackVisionModels =
    {
        "gemini-3.5-flash-lite",
        "gemini-2.5-flash-lite",
        "gemini-2.5-flash",
        "gemini-2.0-flash"
    };

    private static readonly SemaphoreSlim CatalogLock = new(1, 1);
    private static List<string>? _cachedFreeVisionModels;
    private static DateTime _cachedAtUtc = DateTime.MinValue;
    private static string? _lastWorkingModel;
    private static List<string>? _cachedGeminiModels;
    private static DateTime _cachedGeminiAtUtc = DateTime.MinValue;
    private static string? _lastWorkingGeminiModel;

    private const string ExtractionPrompt =
        "You are an expert accountant extracting product rows from a Pakistani wholesale/retail purchase bill image. " +
        "The bill may be handwritten or printed, in English, Urdu, or mixed English+Urdu, and columns may be Right-to-Left (RTL) or Left-to-Right (LTR). " +
        "Typical columns are: Quantity (عدد / Qty / Stock), Product Name / Model Code (e.g. 8609, 2602 لیدر, وائٹ Paris, K88), Unit Price (Rate), and Line Total (Qty * Rate). " +
        "RULES:\n" +
        "1. Translate any Urdu product words into clean English (e.g. '2602 لیدر' -> '2602 Leather', 'وائٹ Paris' -> 'White Paris', 'براؤن' -> 'Brown').\n" +
        "2. Convert all Urdu/Arabic digits to standard English digits.\n" +
        "3. Verify Stock * PurchasePrice == LineTotal on each row. Skip header, supplier, date, and Grand Total rows.\n" +
        "4. Infer Category from: Jackets, Casual Shirt, Formal Shirts, Polo Shirt, Shoes (or empty string if unsure), and Unit from: Pcs or Pair.\n" +
        "5. Return ONLY valid JSON (no markdown, no explanation) with this exact structure:\n" +
        "{\"items\":[{\"name\":\"2602 Leather\",\"stock\":30,\"purchasePrice\":5500,\"lineTotal\":165000,\"category\":\"Jackets\",\"unit\":\"Pcs\",\"originalUrdu\":\"2602 لیدر\"}]}";

    public static async Task<AiBillScannerSettingsDto> GetSettingsAsync(ISettingService settingService)
    {
        var all = (await settingService.GetAllAsync())
            .ToDictionary(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase);

        int dailyLimit = 50;
        if (all.TryGetValue(KeyDailyLimit, out var dlStr) && int.TryParse(dlStr, out var parsedDl))
            dailyLimit = Math.Clamp(parsedDl, 0, 10000);

        int cooldown = 5;
        if (all.TryGetValue(KeyCooldownSeconds, out var cdStr) && int.TryParse(cdStr, out var parsedCd))
            cooldown = Math.Clamp(parsedCd, 0, 120);

        return new AiBillScannerSettingsDto
        {
            Provider = all.TryGetValue(KeyProvider, out var p) && !string.IsNullOrWhiteSpace(p) ? p.Trim() : "OpenRouter",
            ApiKey = all.TryGetValue(KeyApiKey, out var k) && k != null ? k.Trim() : string.Empty,
            Model = all.TryGetValue(KeyModel, out var m) && !string.IsNullOrWhiteSpace(m) ? m.Trim() : "auto",
            DailyScanLimit = dailyLimit,
            CooldownSeconds = cooldown
        };
    }

    public static async Task SaveSettingsAsync(ISettingService settingService, AiBillScannerSettingsDto settings)
    {
        await settingService.SetValueAsync(KeyProvider, string.IsNullOrWhiteSpace(settings.Provider) ? "OpenRouter" : settings.Provider.Trim());
        await settingService.SetValueAsync(KeyApiKey, settings.ApiKey?.Trim() ?? string.Empty);
        await settingService.SetValueAsync(KeyModel, string.IsNullOrWhiteSpace(settings.Model) ? "auto" : settings.Model.Trim());
        await settingService.SetValueAsync(KeyDailyLimit, Math.Clamp(settings.DailyScanLimit, 0, 10000).ToString());
        await settingService.SetValueAsync(KeyCooldownSeconds, Math.Clamp(settings.CooldownSeconds, 0, 120).ToString());
    }

    public static async Task<AiBillQuotaStatus> GetQuotaStatusAsync(
        ISettingService settingService,
        DateTime? todayOverride = null,
        DateTime? utcNowOverride = null)
    {
        var all = (await settingService.GetAllAsync())
            .ToDictionary(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase);

        int dailyLimit = 50;
        if (all.TryGetValue(KeyDailyLimit, out var dlStr) && int.TryParse(dlStr, out var parsedDl))
            dailyLimit = Math.Clamp(parsedDl, 0, 10000);

        int cooldownSec = 5;
        if (all.TryGetValue(KeyCooldownSeconds, out var cdStr) && int.TryParse(cdStr, out var parsedCd))
            cooldownSec = Math.Clamp(parsedCd, 0, 120);

        string todayStr = (todayOverride ?? DateTime.Today).ToString("yyyy-MM-dd");
        int usedToday = 0;
        if (all.TryGetValue(KeyScanDate, out var savedDate) &&
            string.Equals(savedDate?.Trim(), todayStr, StringComparison.Ordinal) &&
            all.TryGetValue(KeyScanCountToday, out var cntStr) &&
            int.TryParse(cntStr, out var parsedCnt) &&
            parsedCnt > 0)
        {
            usedToday = parsedCnt;
        }

        int remaining = dailyLimit <= 0 ? int.MaxValue : Math.Max(0, dailyLimit - usedToday);

        int cooldownLeft = 0;
        if (cooldownSec > 0 && _lastAiScanUtc != DateTime.MinValue)
        {
            double elapsed = ((utcNowOverride ?? DateTime.UtcNow) - _lastAiScanUtc).TotalSeconds;
            if (elapsed >= 0 && elapsed < cooldownSec)
                cooldownLeft = (int)Math.Ceiling(cooldownSec - elapsed);
        }

        return new AiBillQuotaStatus(usedToday, dailyLimit, remaining, cooldownLeft);
    }

    public static async Task EnsureCanScanAsync(
        ISettingService settingService,
        DateTime? todayOverride = null,
        DateTime? utcNowOverride = null)
    {
        var status = await GetQuotaStatusAsync(settingService, todayOverride, utcNowOverride);
        if (status.DailyLimit > 0 && status.RemainingToday <= 0)
        {
            throw new InvalidOperationException(
                $"Daily AI bill scan limit reached ({status.UsedToday} / {status.DailyLimit}).\n" +
                "You can try again tomorrow or increase the Daily Scan Limit in Settings → General Info.");
        }

        if (status.CooldownRemainingSeconds > 0)
        {
            throw new InvalidOperationException(
                $"Please wait {status.CooldownRemainingSeconds} second(s) before scanning another bill (rate-limit protection).");
        }
    }

    public static async Task RecordSuccessfulScanAsync(
        ISettingService settingService,
        DateTime? todayOverride = null,
        DateTime? utcNowOverride = null)
    {
        var all = (await settingService.GetAllAsync())
            .ToDictionary(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase);

        string todayStr = (todayOverride ?? DateTime.Today).ToString("yyyy-MM-dd");
        int usedToday = 0;
        if (all.TryGetValue(KeyScanDate, out var savedDate) &&
            string.Equals(savedDate?.Trim(), todayStr, StringComparison.Ordinal) &&
            all.TryGetValue(KeyScanCountToday, out var cntStr) &&
            int.TryParse(cntStr, out var parsedCnt) &&
            parsedCnt > 0)
        {
            usedToday = parsedCnt;
        }

        await settingService.SetValueAsync(KeyScanDate, todayStr);
        await settingService.SetValueAsync(KeyScanCountToday, (usedToday + 1).ToString());
        _lastAiScanUtc = utcNowOverride ?? DateTime.UtcNow;
    }

    public static void ResetCooldownForTests() => _lastAiScanUtc = DateTime.MinValue;

    public static async Task<(bool Success, string Message)> TestConnectionAsync(AiBillScannerSettingsDto settings, CancellationToken ct = default)
    {
        if (string.Equals(settings.Provider, "Offline", StringComparison.OrdinalIgnoreCase))
            return (true, "Offline OCR mode is selected (no API key required).");

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            return (false, "Please paste an API key first.");

        try
        {
            if (string.Equals(settings.Provider, "Gemini", StringComparison.OrdinalIgnoreCase))
            {
                bool isAuto = string.IsNullOrWhiteSpace(settings.Model) ||
                              settings.Model.Equals("auto", StringComparison.OrdinalIgnoreCase);
                if (isAuto)
                {
                    string listUrl = $"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(settings.ApiKey.Trim())}";
                    using var resp = await Http.GetAsync(listUrl, ct);
                    string body = await resp.Content.ReadAsStringAsync(ct);
                    if (resp.IsSuccessStatusCode)
                    {
                        var available = ParseGeminiModelsFromCatalog(body);
                        string top = available.FirstOrDefault() ?? GeminiFallbackVisionModels[0];
                        return (true, $"Google Gemini key verified successfully! Auto-selected model: {top}");
                    }
                    return (false, $"Gemini returned {(int)resp.StatusCode}: {Truncate(body, 180)}");
                }
                else
                {
                    string model = settings.Model.Trim();
                    string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}?key={Uri.EscapeDataString(settings.ApiKey.Trim())}";
                    using var resp = await Http.GetAsync(url, ct);
                    if (resp.IsSuccessStatusCode)
                        return (true, $"Google Gemini key verified successfully (Model: {model}).");
                    string err = await resp.Content.ReadAsStringAsync(ct);
                    return (false, $"Gemini returned {(int)resp.StatusCode}: {Truncate(err, 180)}");
                }
            }
            else
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, "https://openrouter.ai/api/v1/auth/key");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
                using var resp = await Http.SendAsync(req, ct);
                if (resp.IsSuccessStatusCode)
                    return (true, "OpenRouter API key verified successfully! Auto-free vision models are ready.");
                string err = await resp.Content.ReadAsStringAsync(ct);
                return (false, $"OpenRouter returned {(int)resp.StatusCode}: {Truncate(err, 180)}");
            }
        }
        catch (Exception ex)
        {
            return (false, $"Connection failed: {ex.Message}");
        }
    }

    public static async Task<BillImageExtractionResult> ExtractFromImageAsync(
        string imagePath,
        AiBillScannerSettingsDto settings,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            throw new FileNotFoundException("Selected bill image could not be found.", imagePath);

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            throw new InvalidOperationException("No AI API key is configured in Settings.");

        byte[] jpegBytes = PrepareImageJpegForApi(imagePath);
        string base64 = Convert.ToBase64String(jpegBytes);

        string rawJson;
        string modelUsed;

        if (string.Equals(settings.Provider, "Gemini", StringComparison.OrdinalIgnoreCase))
        {
            (rawJson, modelUsed) = await CallGeminiWithAutoFallbackAsync(settings.ApiKey.Trim(), settings.Model, base64, ct);
        }
        else
        {
            (rawJson, modelUsed) = await CallOpenRouterWithAutoFallbackAsync(settings.ApiKey.Trim(), settings.Model, base64, ct);
        }

        var rows = ParseAiJsonResponse(rawJson);
        int verified = rows.Count(r => r.StatusNote?.Contains("Verified", StringComparison.OrdinalIgnoreCase) == true);
        int review = rows.Count(r => r.StatusNote?.Contains("Check", StringComparison.OrdinalIgnoreCase) == true);

        return new BillImageExtractionResult(rows, rawJson, $"{settings.Provider} ({modelUsed})", verified, review);
    }

    private static async Task<(string Content, string ModelUsed)> CallOpenRouterWithAutoFallbackAsync(
        string apiKey,
        string configuredModel,
        string base64Jpeg,
        CancellationToken ct)
    {
        var candidates = new List<string>();
        bool isAuto = string.IsNullOrWhiteSpace(configuredModel) ||
                      configuredModel.Equals("auto", StringComparison.OrdinalIgnoreCase);

        if (!isAuto)
            candidates.Add(configuredModel.Trim());

        // Try the model that worked last time first (fastest path)
        if (!string.IsNullOrWhiteSpace(_lastWorkingModel) &&
            !candidates.Contains(_lastWorkingModel, StringComparer.OrdinalIgnoreCase))
            candidates.Add(_lastWorkingModel);

        var liveModels = await GetFreeVisionModelsAsync(ct);
        foreach (var freeModel in liveModels)
        {
            if (!candidates.Contains(freeModel, StringComparer.OrdinalIgnoreCase))
                candidates.Add(freeModel);
        }

        var errors = new List<string>();
        foreach (var model in candidates)
        {
            using var modelCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            modelCts.CancelAfter(PerModelTimeout);
            try
            {
                var payload = new
                {
                    model,
                    temperature = 0.0,
                    messages = new object[]
                    {
                        new
                        {
                            role = "user",
                            content = new object[]
                            {
                                new { type = "text", text = ExtractionPrompt },
                                new
                                {
                                    type = "image_url",
                                    image_url = new { url = $"data:image/jpeg;base64,{base64Jpeg}" }
                                }
                            }
                        }
                    }
                };

                using var req = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/chat/completions");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                req.Headers.TryAddWithoutValidation("HTTP-Referer", "https://looperofficial.com");
                req.Headers.TryAddWithoutValidation("X-Title", "Walk & Wear Mall POS");
                req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                using var resp = await Http.SendAsync(req, modelCts.Token);
                string body = await resp.Content.ReadAsStringAsync(modelCts.Token);

                if (!resp.IsSuccessStatusCode)
                {
                    errors.Add($"{model}: HTTP {(int)resp.StatusCode} ({Truncate(body, 120)})");
                    if ((int)resp.StatusCode == 404 && _lastWorkingModel == model)
                        _lastWorkingModel = null;
                    // Stop immediately on 401/402 (invalid key / auth failure)
                    if ((int)resp.StatusCode == 401 || (int)resp.StatusCode == 403)
                        throw new InvalidOperationException($"OpenRouter authentication failed (HTTP {(int)resp.StatusCode}). Please check your API key in Settings.");
                    continue;
                }

                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                    choices.GetArrayLength() > 0 &&
                    choices[0].TryGetProperty("message", out var msg) &&
                    msg.TryGetProperty("content", out var contentEl))
                {
                    string content = contentEl.GetString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(content))
                    {
                        string actualModel = doc.RootElement.TryGetProperty("model", out var mEl) && !string.IsNullOrWhiteSpace(mEl.GetString())
                            ? mEl.GetString()!
                            : model;
                        _lastWorkingModel = model;
                        return (content, actualModel);
                    }
                }

                errors.Add($"{model}: Empty response");
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                errors.Add($"{model}: timed out after {PerModelTimeout.TotalSeconds:0}s, trying next model");
            }
            catch (Exception ex)
            {
                errors.Add($"{model}: {ex.Message}");
            }
        }

        throw new InvalidOperationException(
            "All OpenRouter free vision models are currently busy or unavailable. Please try again in a minute, " +
            "or switch to 'Google Gemini (AI Studio Free)' in Settings.\n\n" +
            string.Join("\n", errors.Take(6)));
    }

    /// <summary>
    /// Fetches the live OpenRouter catalogue and returns every currently-available FREE model that accepts
    /// image input and returns text. Cached for 6 hours. Falls back to a built-in list if offline.
    /// </summary>
    public static async Task<List<string>> GetFreeVisionModelsAsync(CancellationToken ct = default)
    {
        if (_cachedFreeVisionModels != null && DateTime.UtcNow - _cachedAtUtc < TimeSpan.FromHours(6))
            return _cachedFreeVisionModels;

        await CatalogLock.WaitAsync(ct);
        try
        {
            if (_cachedFreeVisionModels != null && DateTime.UtcNow - _cachedAtUtc < TimeSpan.FromHours(6))
                return _cachedFreeVisionModels;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(15));
            string body = await Http.GetStringAsync("https://openrouter.ai/api/v1/models", cts.Token);

            var models = ParseFreeVisionModelsFromCatalog(body);
            if (models.Count > 0)
            {
                _cachedFreeVisionModels = models;
                _cachedAtUtc = DateTime.UtcNow;
                return models;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Ignore catalogue failures; use built-in fallback below
        }
        finally
        {
            CatalogLock.Release();
        }

        return OpenRouterFreeVisionModels.ToList();
    }

    public static List<string> ParseFreeVisionModelsFromCatalog(string catalogJson)
    {
        var result = new List<(string Id, int Score)>();
        using var doc = JsonDocument.Parse(catalogJson);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            return new List<string>();

        foreach (var m in data.EnumerateArray())
        {
            string id = m.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(id)) continue;

            if (!m.TryGetProperty("pricing", out var pricing)) continue;
            if (!IsZeroPrice(pricing, "prompt") || !IsZeroPrice(pricing, "completion")) continue;

            if (!m.TryGetProperty("architecture", out var arch)) continue;
            if (!ArrayContains(arch, "input_modalities", "image")) continue;
            if (arch.TryGetProperty("output_modalities", out _) && !ArrayContains(arch, "output_modalities", "text")) continue;

            string lower = id.ToLowerInvariant();
            int score = 50;
            if (lower == "openrouter/free") score = 1;                 // generic router: last resort
            if (lower.Contains("gemini")) score += 40;
            if (lower.Contains("qwen") && lower.Contains("vl")) score += 35;
            if (lower.Contains("gemma")) score += 30;
            if (lower.Contains("-vl") || lower.Contains("vision")) score += 20;
            if (lower.Contains("reasoning") || lower.Contains("thinking")) score -= 25; // slow
            if (lower.Contains("nano") || lower.Contains("mini")) score -= 10;

            result.Add((id, score));
        }

        return result.OrderByDescending(r => r.Score).Select(r => r.Id).ToList();
    }

    private static bool IsZeroPrice(JsonElement pricing, string name)
    {
        if (!pricing.TryGetProperty(name, out var p)) return false;
        string s = p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : p.ToString();
        return decimal.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) && v == 0m;
    }

    private static bool ArrayContains(JsonElement parent, string prop, string value)
    {
        if (!parent.TryGetProperty(prop, out var arr) || arr.ValueKind != JsonValueKind.Array) return false;
        foreach (var item in arr.EnumerateArray())
        {
            if (string.Equals(item.GetString(), value, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static async Task<(string Content, string ModelUsed)> CallGeminiWithAutoFallbackAsync(
        string apiKey,
        string configuredModel,
        string base64Jpeg,
        CancellationToken ct)
    {
        var candidates = new List<string>();
        bool isAuto = string.IsNullOrWhiteSpace(configuredModel) ||
                      configuredModel.Equals("auto", StringComparison.OrdinalIgnoreCase);

        if (!isAuto)
            candidates.Add(configuredModel.Trim());

        if (!string.IsNullOrWhiteSpace(_lastWorkingGeminiModel) &&
            !candidates.Contains(_lastWorkingGeminiModel, StringComparer.OrdinalIgnoreCase))
            candidates.Add(_lastWorkingGeminiModel);

        var liveModels = await GetGeminiVisionModelsAsync(apiKey, ct);
        foreach (var gm in liveModels)
        {
            if (!candidates.Contains(gm, StringComparer.OrdinalIgnoreCase))
                candidates.Add(gm);
        }

        foreach (var fb in GeminiFallbackVisionModels)
        {
            if (!candidates.Contains(fb, StringComparer.OrdinalIgnoreCase))
                candidates.Add(fb);
        }

        var errors = new List<string>();
        foreach (var model in candidates)
        {
            using var modelCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            modelCts.CancelAfter(PerModelTimeout);
            try
            {
                string result = await CallGeminiVisionAsync(apiKey, model, base64Jpeg, modelCts.Token);
                _lastWorkingGeminiModel = model;
                return (result, model);
            }
            catch (GeminiHttpException ex)
            {
                errors.Add($"{model}: HTTP {ex.StatusCode} ({Truncate(ex.Body, 120)})");
                if (ex.StatusCode == 401 || ex.StatusCode == 403 ||
                    (ex.StatusCode == 400 && ex.Body.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException($"Google Gemini API key error (HTTP {ex.StatusCode}). Please check your API key in Settings.");
                }
                if (ex.StatusCode == 404 && _lastWorkingGeminiModel == model)
                    _lastWorkingGeminiModel = null;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                errors.Add($"{model}: timed out after {PerModelTimeout.TotalSeconds:0}s");
            }
            catch (Exception ex)
            {
                errors.Add($"{model}: {ex.Message}");
            }
        }

        throw new InvalidOperationException(
            "Google Gemini could not process the bill with any available model.\n\n" +
            string.Join("\n", errors.Take(5)));
    }

    public static async Task<List<string>> GetGeminiVisionModelsAsync(string apiKey, CancellationToken ct = default)
    {
        if (_cachedGeminiModels != null && DateTime.UtcNow - _cachedGeminiAtUtc < TimeSpan.FromHours(6))
            return _cachedGeminiModels;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(15));
            string url = $"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(apiKey)}";
            string body = await Http.GetStringAsync(url, cts.Token);
            var parsed = ParseGeminiModelsFromCatalog(body);
            if (parsed.Count > 0)
            {
                _cachedGeminiModels = parsed;
                _cachedGeminiAtUtc = DateTime.UtcNow;
                return parsed;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Fall back to built-in Gemini list
        }

        return GeminiFallbackVisionModels.ToList();
    }

    public static List<string> ParseGeminiModelsFromCatalog(string catalogJson)
    {
        var result = new List<(string Id, int Score)>();
        using var doc = JsonDocument.Parse(catalogJson);
        if (!doc.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array)
            return new List<string>();

        foreach (var m in models.EnumerateArray())
        {
            string fullName = m.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(fullName)) continue;
            string id = fullName.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
                ? fullName["models/".Length..]
                : fullName;

            if (!ArrayContains(m, "supportedGenerationMethods", "generateContent")) continue;

            string lower = id.ToLowerInvariant();
            if (!lower.Contains("gemini")) continue;
            if (lower.Contains("embedding") || lower.Contains("tts") || lower.Contains("imagen") ||
                lower.Contains("veo") || lower.Contains("robotics") || lower.Contains("aqa") ||
                lower.Contains("native-audio"))
                continue;

            int score = 50;
            if (lower.Contains("flash")) score += 40;
            if (lower.Contains("3.5")) score += 30;
            else if (lower.Contains("3.0") || lower.Contains("3-")) score += 25;
            else if (lower.Contains("2.5")) score += 20;
            else if (lower.Contains("2.0")) score += 10;
            if (lower.Contains("lite")) score += 5; // Fastest & highest free-tier quota
            if (lower.Contains("exp") || lower.Contains("preview")) score -= 3;

            result.Add((id, score));
        }

        return result.OrderByDescending(r => r.Score).Select(r => r.Id).ToList();
    }

    private sealed class GeminiHttpException : Exception
    {
        public int StatusCode { get; }
        public string Body { get; }
        public GeminiHttpException(int statusCode, string body) : base($"HTTP {statusCode}")
        {
            StatusCode = statusCode;
            Body = body;
        }
    }

    private static async Task<string> CallGeminiVisionAsync(
        string apiKey,
        string model,
        string base64Jpeg,
        CancellationToken ct)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        var payload = new
        {
            contents = new object[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = ExtractionPrompt },
                        new
                        {
                            inline_data = new
                            {
                                mime_type = "image/jpeg",
                                data = base64Jpeg
                            }
                        }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.0,
                responseMimeType = "application/json"
            }
        };

        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var resp = await Http.PostAsync(url, content, ct);
        string body = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
            throw new GeminiHttpException((int)resp.StatusCode, body);

        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("candidates", out var cands) &&
            cands.GetArrayLength() > 0 &&
            cands[0].TryGetProperty("content", out var cEl) &&
            cEl.TryGetProperty("parts", out var parts) &&
            parts.GetArrayLength() > 0 &&
            parts[0].TryGetProperty("text", out var textEl))
        {
            return textEl.GetString() ?? string.Empty;
        }

        throw new InvalidOperationException("Google Gemini returned an empty response.");
    }

    public static List<ExcelProductImportRow> ParseAiJsonResponse(string rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse))
            return new List<ExcelProductImportRow>();

        string json = rawResponse.Trim();
        // Strip markdown ```json ... ``` fences if present
        if (json.StartsWith("```", StringComparison.Ordinal))
        {
            int firstNewline = json.IndexOf('\n');
            if (firstNewline >= 0) json = json[(firstNewline + 1)..];
            int lastFence = json.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0) json = json[..lastFence];
            json = json.Trim();
        }

        // Extract outermost JSON object or array if model added preamble text
        int objStart = json.IndexOf('{');
        int objEnd = json.LastIndexOf('}');
        if (objStart >= 0 && objEnd > objStart)
            json = json[objStart..(objEnd + 1)];

        using var doc = JsonDocument.Parse(json);
        JsonElement itemsEl;
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
            itemsEl = doc.RootElement;
        else if (doc.RootElement.TryGetProperty("items", out var found) && found.ValueKind == JsonValueKind.Array)
            itemsEl = found;
        else
            return new List<ExcelProductImportRow>();

        var rows = new List<ExcelProductImportRow>();
        int idx = 0;

        foreach (var el in itemsEl.EnumerateArray())
        {
            idx++;
            string rawName = GetStringProp(el, "name", "productName", "product_name", "item");
            if (string.IsNullOrWhiteSpace(rawName))
                continue;

            string translatedName = UrduRetailTranslator.TranslateToEnglish(rawName);
            int stock = Math.Max(1, (int)Math.Round(GetDecimalProp(el, "stock", "qty", "quantity")));
            decimal price = GetDecimalProp(el, "purchasePrice", "purchase_price", "price", "rate", "unitPrice");
            decimal lineTotal = GetDecimalProp(el, "lineTotal", "line_total", "total");

            if (price <= 0m && lineTotal > 0m && stock > 0)
                price = Math.Round(lineTotal / stock, 2, MidpointRounding.AwayFromZero);

            string statusNote = "✓ AI Extracted";
            if (lineTotal > 0m && price > 0m && stock > 0)
            {
                if (Math.Abs(stock * price - lineTotal) <= Math.Max(1m, lineTotal * 0.005m))
                    statusNote = "✓ AI Math Verified";
                else
                    statusNote = "⚠ Check Qty/Price";
            }

            string category = GetStringProp(el, "category", "categoryName");
            if (string.IsNullOrWhiteSpace(category))
                category = UrduRetailTranslator.InferCategory(translatedName);

            string unitRaw = GetStringProp(el, "unit");
            string unit = string.IsNullOrWhiteSpace(unitRaw)
                ? UrduRetailTranslator.InferUnit(translatedName)
                : ExcelProductImportService.NormalizeUnit(unitRaw);

            string origUrdu = GetStringProp(el, "originalUrdu", "original_urdu");

            rows.Add(new ExcelProductImportRow
            {
                RowNumber = idx,
                Name = translatedName,
                CategoryName = category,
                Unit = unit,
                SheetPurchasePrice = price,
                Stock = stock,
                MinimumStock = 5,
                Description = string.IsNullOrWhiteSpace(origUrdu) ? null : $"Original Urdu: {origUrdu}",
                StatusNote = statusNote
            });
        }

        return ExcelProductImportService.ConsolidateDuplicateRows(rows);
    }

    private static byte[] PrepareImageJpegForApi(string imagePath)
    {
        using var original = SKBitmap.Decode(imagePath)
            ?? throw new InvalidOperationException("Unable to decode the selected image file.");

        int maxDim = 1600;
        int w = original.Width;
        int h = original.Height;
        if (w > maxDim || h > maxDim)
        {
            float scale = (float)maxDim / Math.Max(w, h);
            w = Math.Max(1, (int)Math.Round(w * scale));
            h = Math.Max(1, (int)Math.Round(h * scale));
        }

        using var resized = (w != original.Width || h != original.Height)
            ? original.Resize(new SKImageInfo(w, h), SKFilterQuality.High)
            : original.Copy();

        using var image = SKImage.FromBitmap(resized);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 85);
        return data.ToArray();
    }

    private static string GetStringProp(JsonElement el, params string[] names)
    {
        foreach (var n in names)
        {
            if (el.TryGetProperty(n, out var prop) && prop.ValueKind == JsonValueKind.String)
                return prop.GetString()?.Trim() ?? string.Empty;
        }
        return string.Empty;
    }

    private static decimal GetDecimalProp(JsonElement el, params string[] names)
    {
        foreach (var n in names)
        {
            if (!el.TryGetProperty(n, out var prop)) continue;
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out decimal d))
                return d;
            if (prop.ValueKind == JsonValueKind.String)
            {
                string s = UrduRetailTranslator.NormalizeDigits(prop.GetString()).Replace(",", "").Trim();
                if (decimal.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal parsed))
                    return parsed;
            }
        }
        return 0m;
    }

    private static string Truncate(string s, int max) =>
        string.IsNullOrEmpty(s) || s.Length <= max ? s : s[..max] + "...";
}
