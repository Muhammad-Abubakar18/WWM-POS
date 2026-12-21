using POSBilling.Common.Enums;

namespace POSBilling.Data.Models;

/// <summary>Salesman entity — tracks store sales representatives and cashiers</summary>
public class Salesman
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public decimal CommissionRate { get; set; } = 0; // % rate or fixed PKR per unit depending on CommissionBasis
    public CommissionBasis CommissionBasis { get; set; } = CommissionBasis.PercentOfSale;
    public decimal MonthlySalary { get; set; } = 0;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation
    public ICollection<Sale> Sales { get; set; } = new List<Sale>();
    public ICollection<SalesmanLedgerEntry> LedgerEntries { get; set; } = new List<SalesmanLedgerEntry>();
}
