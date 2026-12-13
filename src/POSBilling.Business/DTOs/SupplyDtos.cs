using System;
using System.Collections.Generic;
using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public class SupplyShipmentDto
{
    public int Id { get; set; }
    public SupplyType Type { get; set; } = SupplyType.Import;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string PartyName { get; set; } = string.Empty;
    public string? ContactPhone { get; set; }
    public string? CountryOrPort { get; set; }
    public DateTime OrderDate { get; set; } = DateTime.Today;
    public DateTime? DueDate { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    public ShipmentStatus ShipmentStatus { get; set; } = ShipmentStatus.Received;
    public string? Notes { get; set; }
    public int AlertThresholdDays { get; set; } = 3;
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<SupplyShipmentItemDto> Items { get; set; } = new();
}

public class SupplyShipmentItemDto
{
    public int Id { get; set; }
    public int SupplyShipmentId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public int? BrandId { get; set; }
    public string? BrandName { get; set; }
    public int? ProductVariantId { get; set; }
    public string? SelectedSize { get; set; }
    public string? SelectedColor { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal TotalPrice { get; set; }
}

public class SupplyHistoryLogDto
{
    public int Id { get; set; }
    public int SupplyShipmentId { get; set; }
    public SupplyType Type { get; set; } = SupplyType.Import;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string PartyName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public string Status { get; set; } = "Logged";
    public string? HandledBy { get; set; }
    public string? Notes { get; set; }
    public DateTime LoggedAt { get; set; } = DateTime.Now;
}

public class ProductAliasDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string AliasText { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class OcrScanResultDto
{
    public string BillNumber { get; set; } = string.Empty;
    public DateTime? BillDate { get; set; }
    public string? RawSupplierName { get; set; }
    public decimal GrandTotal { get; set; }
    public List<OcrParsedItemDto> Items { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public bool Success => string.IsNullOrEmpty(ErrorMessage);
}

public class OcrParsedItemDto
{
    public int LineNumber { get; set; }
    public string RawDescription { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal Rate { get; set; }
    public decimal Amount { get; set; }
    public int[]? BoundingBox { get; set; } // [x, y, w, h]

    // Matching results
    public int? MatchedProductId { get; set; }
    public string? MatchedProductName { get; set; }
    public int? MatchedVariantId { get; set; }
    public string? MatchedVariantInfo { get; set; }
    public double Confidence { get; set; } // 0.0 to 1.0
    public string MatchStatus { get; set; } = "SELECT"; // "OK", "REVIEW", "SELECT"
}
