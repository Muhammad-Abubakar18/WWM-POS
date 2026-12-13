namespace POSBilling.Data.Models;

/// <summary>Brand entity — manages sport equipment brands (Nike, Adidas, etc.)</summary>
public class Brand
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Country { get; set; }      // e.g. USA, Germany
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation
    public ICollection<Product> Products { get; set; } = new List<Product>();
}
