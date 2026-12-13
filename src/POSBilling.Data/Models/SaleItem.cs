namespace POSBilling.Data.Models;

public class SaleItem
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public int? ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal TotalPrice { get; set; }

    // Outsource product properties
    public bool IsOutsourced { get; set; } = false;
    public string? OutsourceItemName { get; set; }
    public string? OutsourceSupplier { get; set; }
    public bool IsCostSettled { get; set; } = false;

    // Variant snapshot (chosen color/size)
    public int? ProductVariantId { get; set; }
    public string? SelectedSize { get; set; }
    public string? SelectedColor { get; set; }

    // Warranty snapshot (copied from product at time of sale)
    public int? WarrantyDays { get; set; }
    public DateTime? WarrantyExpiresAt { get; set; }

    // Navigation
    public Sale? Sale { get; set; }
    public Product? Product { get; set; }
    public ProductVariant? ProductVariant { get; set; }
}

