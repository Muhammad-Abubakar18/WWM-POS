using System.Collections.Generic;

namespace POSBilling.Business.DTOs;

public enum BarcodeCodeType
{
    Barcode128 = 0,
    QrCode = 1
}

public class LabelSettingsDto
{
    public string? PrinterName { get; set; }
    public int WidthMm { get; set; } = 50;
    public int HeightMm { get; set; } = 25;
    public BarcodeCodeType DefaultCodeType { get; set; } = BarcodeCodeType.Barcode128;
    public bool ShowStoreName { get; set; } = true;
    public bool ShowPrice { get; set; } = true;
    public bool ShowDiscountedPrice { get; set; } = false;
    public float ProductFontSize { get; set; } = 7.0f;
    public float PriceFontSize { get; set; } = 7.5f;
    public int CodeSizePercent { get; set; } = 100;
    public float OffsetXmm { get; set; } = 0f;
    public float OffsetYmm { get; set; } = 0f;
}

public class LabelPrintItemDto
{
    public int? ProductVariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? VariantLabel { get; set; }
    public string Code { get; set; } = string.Empty;
    public decimal SellingPrice { get; set; }
    public decimal? DiscountedPrice { get; set; }
    public int CurrentStock { get; set; }
    public int PrintQuantity { get; set; } = 1;
    public bool IsSelected { get; set; } = true;
}

public class LabelPrintRequestDto
{
    public BarcodeCodeType CodeType { get; set; } = BarcodeCodeType.Barcode128;
    public string StoreName { get; set; } = string.Empty;
    public string Currency { get; set; } = "PKR";
    public LabelSettingsDto Settings { get; set; } = new();
    public List<LabelPrintItemDto> Items { get; set; } = new();
}
