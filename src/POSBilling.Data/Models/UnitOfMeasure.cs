namespace POSBilling.Data.Models;

/// <summary>
/// Unit of Measurement entity — manages measurement units/categories (Kg, Ft, Pcs, Meter, Gram, Box, etc.)
/// </summary>
public class UnitOfMeasure
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;       // e.g. Pieces, Kilogram, Foot, Meter, Gram
    public string? Symbol { get; set; }                    // e.g. Pcs, Kg, Ft, m, g, Box
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
