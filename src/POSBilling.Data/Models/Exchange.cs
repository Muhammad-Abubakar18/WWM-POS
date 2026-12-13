namespace POSBilling.Data.Models;

/// <summary>
/// Exchange/Swap record — customer returns a purchased item and receives a different variant
/// (e.g. different size or color). Stock is restored for the returned item and deducted for the new one.
/// </summary>
public class Exchange
{
    public int Id { get; set; }
    public int OriginalSaleItemId { get; set; }   // The SaleItem being returned
    public int OriginalProductId { get; set; }     // Snapshot of what was originally sold
    public int NewProductId { get; set; }          // The replacement product (different size/color)
    public int? CustomerId { get; set; }
    public int? UserId { get; set; }

    public int Quantity { get; set; } = 1;
    public decimal OriginalUnitPrice { get; set; }
    public decimal NewUnitPrice { get; set; }

    /// <summary>Price difference: positive = customer pays more, negative = refund</summary>
    public decimal PriceDifference { get; set; }

    public string? Notes { get; set; }
    public DateTime ExchangeDate { get; set; } = DateTime.Now;

    // Navigation
    public SaleItem? OriginalSaleItem { get; set; }
    public Product? OriginalProduct { get; set; }
    public Product? NewProduct { get; set; }
    public Customer? Customer { get; set; }
    public User? User { get; set; }
}
