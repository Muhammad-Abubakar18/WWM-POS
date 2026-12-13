using System;

namespace POSBilling.Data.Models;

public class ProductVariant
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string? Size { get; set; }       // e.g. S, M, L, XL, 40, 41, 42
    public string? Color { get; set; }      // e.g. Red, Blue, Black
    public string? Sku { get; set; }        // Variant SKU / Barcode
    public int CurrentStock { get; set; }   // Stock balance for this specific color & size
    public int MinimumStock { get; set; } = 2;
    public decimal? AdditionalPrice { get; set; } // Optional variant price adjustment
    public decimal? PurchasePrice { get; set; }   // Optional variant purchase/cost price
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation
    public Product? Product { get; set; }
}
