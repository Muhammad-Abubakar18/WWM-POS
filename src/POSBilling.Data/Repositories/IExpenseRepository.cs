using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public interface IExpenseRepository
{
    Task<IEnumerable<Expense>> GetByDateRangeAsync(DateTime start, DateTime end);
    Task<Expense?> GetByIdAsync(int id);
    Task<IEnumerable<Expense>> SearchAsync(string term);
    Task<Expense> AddAsync(Expense expense);
    Task UpdateAsync(Expense expense);
    Task DeleteAsync(int id);
    Task<int> AdjustExpensesAsync(DateTime start, DateTime end, string adjustedFrom, string? notes);
}
