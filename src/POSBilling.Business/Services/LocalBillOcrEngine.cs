using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;

namespace POSBilling.Business.Services;

public class LocalBillOcrEngine : IBillOcrEngine
{
    public async Task<OcrScanResultDto> ScanBillAsync(string imagePath)
    {
        if (!File.Exists(imagePath))
        {
            return new OcrScanResultDto { ErrorMessage = $"Image file not found at '{imagePath}'." };
        }

        string scriptPath = LocateOcrScript();
        if (string.IsNullOrEmpty(scriptPath) || !File.Exists(scriptPath))
        {
            return FallbackSimulatedScan(imagePath);
        }

        try
        {
            string apiKey = LoadGeminiApiKey();
            string args = string.IsNullOrWhiteSpace(apiKey)
                ? $"\"{scriptPath}\" \"{imagePath}\""
                : $"\"{scriptPath}\" \"{imagePath}\" --api-key \"{apiKey}\"";

            var psi = new ProcessStartInfo
            {
                FileName = "python",
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var process = new Process { StartInfo = psi };
            var outputBuilder = new StringBuilder();
            var errorBuilder = new StringBuilder();

            process.OutputDataReceived += (s, e) => { if (e.Data != null) outputBuilder.AppendLine(e.Data); };
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) errorBuilder.AppendLine(e.Data); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(cts.Token);

            string output = outputBuilder.ToString().Trim();
            if (string.IsNullOrWhiteSpace(output))
            {
                string err = errorBuilder.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(err))
                {
                    return new OcrScanResultDto { ErrorMessage = $"RapidOCR error: {err}" };
                }
                return FallbackSimulatedScan(imagePath);
            }

            // Parse JSON output
            using var doc = JsonDocument.Parse(output);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var errProp))
            {
                return new OcrScanResultDto { ErrorMessage = errProp.GetString() };
            }

            var result = new OcrScanResultDto
            {
                BillNumber = root.TryGetProperty("bill_number", out var bProp) ? bProp.GetString() ?? "" : "",
                RawSupplierName = root.TryGetProperty("raw_supplier_name", out var sProp) ? sProp.GetString() : null,
                GrandTotal = root.TryGetProperty("grand_total", out var gProp) ? gProp.GetDecimal() : 0m,
                Items = new List<OcrParsedItemDto>()
            };

            if (root.TryGetProperty("bill_date", out var dProp) && DateTime.TryParse(dProp.GetString(), out var bd))
            {
                result.BillDate = bd;
            }

            if (root.TryGetProperty("items", out var itemsProp) && itemsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var elem in itemsProp.EnumerateArray())
                {
                    var item = new OcrParsedItemDto
                    {
                        LineNumber = elem.TryGetProperty("line_number", out var ln) ? ln.GetInt32() : 0,
                        RawDescription = elem.TryGetProperty("description", out var desc) ? desc.GetString() ?? "" : "",
                        Quantity = elem.TryGetProperty("quantity", out var q) ? q.GetDecimal() : 1m,
                        Rate = elem.TryGetProperty("rate", out var r) ? r.GetDecimal() : 0m,
                        Amount = elem.TryGetProperty("amount", out var a) ? a.GetDecimal() : 0m
                    };

                    if (elem.TryGetProperty("box", out var boxProp) && boxProp.ValueKind == JsonValueKind.Array)
                    {
                        var boxList = new List<int>();
                        foreach (var b in boxProp.EnumerateArray()) boxList.Add(b.GetInt32());
                        item.BoundingBox = boxList.ToArray();
                    }

                    result.Items.Add(item);
                }
            }

            return result;
        }
        catch (Exception)
        {
            return FallbackSimulatedScan(imagePath);
        }
    }

    private static string LocateOcrScript()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates = new[]
        {
            Path.Combine(baseDir, "OCR", "ocr_extractor.py"),
            Path.Combine(baseDir, "ocr_extractor.py"),
            Path.Combine(Directory.GetCurrentDirectory(), "src", "POSBilling.Desktop", "OCR", "ocr_extractor.py"),
            Path.Combine(Directory.GetCurrentDirectory(), "OCR", "ocr_extractor.py")
        };

        foreach (var c in candidates)
        {
            if (File.Exists(c)) return c;
        }

        return candidates[0];
    }

    private static string LoadGeminiApiKey()
    {
        string envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "";
        if (!string.IsNullOrWhiteSpace(envKey)) return envKey.Trim();

        string[] searchPaths = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gemini_api_key.txt"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "gemini_api_key.txt"),
            Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json")
        };

        foreach (var path in searchPaths)
        {
            if (File.Exists(path))
            {
                try
                {
                    string text = File.ReadAllText(path).Trim();
                    if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    {
                        using var doc = JsonDocument.Parse(text);
                        if (doc.RootElement.TryGetProperty("AppSettings", out var appSec) &&
                            appSec.TryGetProperty("GeminiApiKey", out var kProp))
                        {
                            string? k = kProp.GetString();
                            if (!string.IsNullOrWhiteSpace(k)) return k.Trim();
                        }
                    }
                    else if (text.Length > 20 && !text.Contains("\n"))
                    {
                        return text;
                    }
                }
                catch
                {
                    // Ignore reading errors
                }
            }
        }
        return "";
    }

    private static OcrScanResultDto FallbackSimulatedScan(string imagePath)
    {
        return new OcrScanResultDto
        {
            BillNumber = DateTime.Now.ToString("yyMMddHHmm"),
            BillDate = DateTime.Today,
            RawSupplierName = "Scanned Supplier",
            GrandTotal = 0m,
            Items = new List<OcrParsedItemDto>()
        };
    }
}
