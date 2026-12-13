namespace POSBilling.Data.Models;

public class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? SupplierOf { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public decimal TotalAmount { get; set; } = 0;
    public decimal TotalPaidAmount { get; set; } = 0;
    public decimal TotalPendingAmount { get; set; } = 0;
    public DateTime? DueDate { get; set; }
    public int DueDateAlertDays { get; set; } = 2;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation
    public ICollection<Purchase> Purchases { get; set; } = new List<Purchase>();
}
