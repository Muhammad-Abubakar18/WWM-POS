using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Data.Context;
using SkiaSharp;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

namespace POSBilling.Business.Services;

public class BarcodeGeneratorService : IBarcodeGeneratorService
{
    private readonly POSBillingDbContext _context;
    private readonly ISettingService _settingService;

    public const string KeyPrinterName = "LabelPrinterName";
    public const string KeyWidthMm = "LabelWidthMm";
    public const string KeyHeightMm = "LabelHeightMm";
    public const string KeyDefaultCodeType = "LabelDefaultCodeType";
    public const string KeyShowStoreName = "LabelShowStoreName";
    public const string KeyShowPrice = "LabelShowPrice";
    public const string KeyShowDiscountedPrice = "LabelShowDiscountedPrice";
    public const string KeyProductFontSize = "LabelProductFontSize";
    public const string KeyPriceFontSize = "LabelPriceFontSize";
    public const string KeyCodeSizePercent = "LabelCodeSizePercent";
    public const string KeyOffsetXmm = "LabelOffsetXmm";
    public const string KeyOffsetYmm = "LabelOffsetYmm";

    public BarcodeGeneratorService(POSBillingDbContext context, ISettingService settingService)
    {
        _context = context;
        _settingService = settingService;
    }

    public byte[] GenerateCodePngBytes(string content, BarcodeCodeType codeType, int widthPx, int heightPx)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Barcode/QR content cannot be empty.", nameof(content));

        int w = Math.Max(60, widthPx);
        int h = Math.Max(40, heightPx);

        var writer = new BarcodeWriterPixelData
        {
            Format = codeType == BarcodeCodeType.QrCode ? BarcodeFormat.QR_CODE : BarcodeFormat.CODE_128,
            Options = codeType == BarcodeCodeType.QrCode
                ? new QrCodeEncodingOptions
                {
                    Width = w,
                    Height = h,
                    Margin = 1,
                    ErrorCorrection = ErrorCorrectionLevel.M,
                    CharacterSet = "UTF-8"
                }
                : new EncodingOptions
                {
                    Width = w,
                    Height = h,
                    Margin = 2,
                    PureBarcode = true
                }
        };

        var pixelData = writer.Write(content.Trim());

        var info = new SKImageInfo(pixelData.Width, pixelData.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        Marshal.Copy(pixelData.Pixels, 0, bitmap.GetPixels(), pixelData.Pixels.Length);

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public async Task<string> GenerateUniqueCodeAsync(string prefix = "WWM", IEnumerable<string>? additionalExistingCodes = null)
    {
        string cleanPrefix = string.IsNullOrWhiteSpace(prefix) ? "WWM" : prefix.Trim().ToUpperInvariant();

        var existingProductCodes = await _context.Products
            .AsNoTracking()
            .Where(p => p.Barcode != null && p.Barcode != "")
            .Select(p => p.Barcode!)
            .ToListAsync();

        var existingVariantCodes = await _context.ProductVariants
            .AsNoTracking()
            .Where(v => v.Sku != null && v.Sku != "")
            .Select(v => v.Sku!)
            .ToListAsync();

        var used = new HashSet<string>(existingProductCodes, StringComparer.OrdinalIgnoreCase);
        foreach (var code in existingVariantCodes) used.Add(code);
        if (additionalExistingCodes != null)
        {
            foreach (var code in additionalExistingCodes)
            {
                if (!string.IsNullOrWhiteSpace(code))
                    used.Add(code.Trim());
            }
        }

        for (int attempt = 0; attempt < 50; attempt++)
        {
            int num = RandomNumberGenerator.GetInt32(10000000, 99999999);
            string candidate = $"{cleanPrefix}-{num}";
            if (!used.Contains(candidate))
                return candidate;
        }

        return $"{cleanPrefix}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 1000000000}";
    }

    public async Task<LabelSettingsDto> GetLabelSettingsAsync()
    {
        var all = (await _settingService.GetAllAsync())
            .ToDictionary(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase);

        int width = 50;
        if (all.TryGetValue(KeyWidthMm, out var wStr) && int.TryParse(wStr, out var parsedW))
            width = Math.Clamp(parsedW, 20, 150);

        int height = 25;
        if (all.TryGetValue(KeyHeightMm, out var hStr) && int.TryParse(hStr, out var parsedH))
            height = Math.Clamp(parsedH, 15, 120);

        var codeType = BarcodeCodeType.Barcode128;
        if (all.TryGetValue(KeyDefaultCodeType, out var ctStr) && Enum.TryParse<BarcodeCodeType>(ctStr, true, out var parsedCt))
            codeType = parsedCt;

        bool showStore = !all.TryGetValue(KeyShowStoreName, out var ssStr) || !bool.TryParse(ssStr, out var parsedSs) || parsedSs;
        bool showPrice = !all.TryGetValue(KeyShowPrice, out var spStr) || !bool.TryParse(spStr, out var parsedSp) || parsedSp;
        bool showDiscounted = all.TryGetValue(KeyShowDiscountedPrice, out var sdStr) && bool.TryParse(sdStr, out var parsedSd) && parsedSd;

        float productFontSize = 7.0f;
        if (all.TryGetValue(KeyProductFontSize, out var pfsStr) && float.TryParse(pfsStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedPfs))
            productFontSize = Math.Clamp(parsedPfs, 4.5f, 16.0f);

        float priceFontSize = 7.5f;
        if (all.TryGetValue(KeyPriceFontSize, out var prfsStr) && float.TryParse(prfsStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedPrfs))
            priceFontSize = Math.Clamp(parsedPrfs, 4.5f, 16.0f);

        int codeSizePercent = 100;
        if (all.TryGetValue(KeyCodeSizePercent, out var cspStr) && int.TryParse(cspStr, out var parsedCsp))
            codeSizePercent = Math.Clamp(parsedCsp, 40, 100);

        float offsetXmm = 0f;
        if (all.TryGetValue(KeyOffsetXmm, out var oxStr) && float.TryParse(oxStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedOx))
            offsetXmm = Math.Clamp(parsedOx, -15f, 15f);

        float offsetYmm = 0f;
        if (all.TryGetValue(KeyOffsetYmm, out var oyStr) && float.TryParse(oyStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedOy))
            offsetYmm = Math.Clamp(parsedOy, -15f, 15f);

        all.TryGetValue(KeyPrinterName, out var printerName);

        return new LabelSettingsDto
        {
            PrinterName = string.IsNullOrWhiteSpace(printerName) ? null : printerName,
            WidthMm = width,
            HeightMm = height,
            DefaultCodeType = codeType,
            ShowStoreName = showStore,
            ShowPrice = showPrice,
            ShowDiscountedPrice = showDiscounted,
            ProductFontSize = productFontSize,
            PriceFontSize = priceFontSize,
            CodeSizePercent = codeSizePercent,
            OffsetXmm = offsetXmm,
            OffsetYmm = offsetYmm
        };
    }

    public async Task SaveLabelSettingsAsync(LabelSettingsDto settings)
    {
        if (settings == null) throw new ArgumentNullException(nameof(settings));

        int width = Math.Clamp(settings.WidthMm, 20, 150);
        int height = Math.Clamp(settings.HeightMm, 15, 120);

        await _settingService.SetValueAsync(KeyPrinterName, settings.PrinterName?.Trim() ?? string.Empty);
        await _settingService.SetValueAsync(KeyWidthMm, width.ToString());
        await _settingService.SetValueAsync(KeyHeightMm, height.ToString());
        await _settingService.SetValueAsync(KeyDefaultCodeType, settings.DefaultCodeType.ToString());
        await _settingService.SetValueAsync(KeyShowStoreName, settings.ShowStoreName.ToString());
        await _settingService.SetValueAsync(KeyShowPrice, settings.ShowPrice.ToString());
        await _settingService.SetValueAsync(KeyShowDiscountedPrice, settings.ShowDiscountedPrice.ToString());
        await _settingService.SetValueAsync(KeyProductFontSize, Math.Clamp(settings.ProductFontSize, 4.5f, 16.0f).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await _settingService.SetValueAsync(KeyPriceFontSize, Math.Clamp(settings.PriceFontSize, 4.5f, 16.0f).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await _settingService.SetValueAsync(KeyCodeSizePercent, Math.Clamp(settings.CodeSizePercent, 40, 100).ToString());
        await _settingService.SetValueAsync(KeyOffsetXmm, Math.Clamp(settings.OffsetXmm, -15f, 15f).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await _settingService.SetValueAsync(KeyOffsetYmm, Math.Clamp(settings.OffsetYmm, -15f, 15f).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
