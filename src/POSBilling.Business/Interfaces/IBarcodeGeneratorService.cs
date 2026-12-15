using System.Collections.Generic;
using System.Threading.Tasks;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IBarcodeGeneratorService
{
    /// <summary>
    /// Generates a crisp PNG image of a Code 128 barcode or QR code for the given content.
    /// </summary>
    byte[] GenerateCodePngBytes(string content, BarcodeCodeType codeType, int widthPx, int heightPx);

    /// <summary>
    /// Generates a unique barcode/SKU string not currently used by any product or variant.
    /// </summary>
    Task<string> GenerateUniqueCodeAsync(string prefix = "WWM", IEnumerable<string>? additionalExistingCodes = null);

    /// <summary>
    /// Loads persisted label printer and dimension settings.
    /// </summary>
    Task<LabelSettingsDto> GetLabelSettingsAsync();

    /// <summary>
    /// Persists label printer and dimension settings.
    /// </summary>
    Task SaveLabelSettingsAsync(LabelSettingsDto settings);
}
