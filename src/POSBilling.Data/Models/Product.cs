namespace POSBilling.Data.Models;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public int? BrandId { get; set; }

    // Sport-specific attributes
    public string? Size { get; set; }       // e.g. S, M, L, XL, 40, 41, 42
    public string? Color { get; set; }      // e.g. Red, Blue, Black
    public string? Sport { get; set; }      // e.g. Football, Cricket, Basketball
    public string? Material { get; set; }   // e.g. Polyester, Leather
    public string? Gender { get; set; }     // e.g. Men, Women, Kids, Unisex

    // Variant support: links a size/color variant to a parent product
    public int? ParentProductId { get; set; }

    // Warranty
    public int? WarrantyDays { get; set; }  // 0 = no warranty

    // Unit of Measurement (e.g. Pcs, Kg, Ft, g, m)
    public string Unit { get; set; } = "Pcs";

    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public int CurrentStock { get; set; }
    public int MinimumStock { get; set; } = 5;
    public string? ImagePath { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public Category? Category { get; set; }
    public Brand? Brand { get; set; }
    public Product? ParentProduct { get; set; }
    public ICollection<Product> Variants { get; set; } = new List<Product>();
    public ICollection<ProductVariant> ProductVariants { get; set; } = new List<ProductVariant>();
    public ICollection<SaleItem> SaleItems { get; set; } = new List<SaleItem>();
    public ICollection<PurchaseItem> PurchaseItems { get; set; } = new List<PurchaseItem>();
    public ICollection<Inventory> InventoryRecords { get; set; } = new List<Inventory>();
}

