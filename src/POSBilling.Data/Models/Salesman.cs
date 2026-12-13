namespace POSBilling.Data.Models;

/// <summary>Salesman entity — tracks sports floor sales representatives and cashiers</summary>
public class Salesman
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public decimal CommissionRate { get; set; } = 0; // commission percentage rate (e.g. 2.5 for 2.5%)
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation
    public ICollection<Sale> Sales { get; set; } = new List<Sale>();
}
