using POSBilling.Common.Enums;

namespace POSBilling.Data.Models;

/// <summary>
/// Tracks salary advances, fines, bonuses, and salary settlements for a salesman.
/// </summary>
public class SalesmanLedgerEntry
{
    public int Id { get; set; }
    public int SalesmanId { get; set; }
    public DateTime EntryDate { get; set; } = DateTime.Now;
    public SalesmanLedgerType EntryType { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
    public int? ExpenseId { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation
    public Salesman? Salesman { get; set; }
    public Expense? Expense { get; set; }
}
