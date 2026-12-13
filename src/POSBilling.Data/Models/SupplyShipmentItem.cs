using System;

namespace POSBilling.Data.Models;

public class SupplyShipmentItem
{
    public int Id { get; set; }
    public int SupplyShipmentId { get; set; }
    public SupplyShipment? SupplyShipment { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public string ProductName { get; set; } = string.Empty;

    public int? ProductVariantId { get; set; }
    public ProductVariant? ProductVariant { get; set; }

    public string? SelectedSize { get; set; }
    public string? SelectedColor { get; set; }

    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
}
