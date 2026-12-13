using System;

namespace POSBilling.Data.Models;

public class SupplierHistory
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string? SupplierOf { get; set; }
    public string? Phone { get; set; }
    public decimal TotalAmount { get; set; } = 0;
    public decimal ClearedAmount { get; set; }
    public decimal RemainingAmount { get; set; } = 0;
    public decimal TotalPaidAmount { get; set; }
    public string? ReceivedBy { get; set; }
    public DateTime ClearedAt { get; set; } = DateTime.Now;
    public string Status { get; set; } = "Cleared";

    // Navigation
    public Supplier? Supplier { get; set; }
}
