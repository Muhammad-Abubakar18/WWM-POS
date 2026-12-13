namespace POSBilling.Data.Models;

/// <summary>Expense entity — manages sports shop operational expenses (rent, utility bills, salaries, etc.)</summary>
public class Expense
{
    public int Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // Rent, Salaries, Electricity, Others etc.
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; } = DateTime.Today;
    public string? Notes { get; set; }
    public bool IsAdjusted { get; set; } = false;
    public string? AdjustedFrom { get; set; } // "Today's Sales", "Month's Sales"
    public DateTime? AdjustedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
