using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IExpenseService
{
    Task<IEnumerable<ExpenseDto>> GetByDateRangeAsync(DateTime start, DateTime end);
    Task<ExpenseDto?> GetByIdAsync(int id);
    Task<IEnumerable<ExpenseDto>> SearchAsync(string term);
    Task<ExpenseDto> CreateAsync(CreateExpenseDto dto);
    Task UpdateAsync(int id, CreateExpenseDto dto);
    Task DeleteAsync(int id);
    Task<int> AdjustExpensesAsync(DateTime start, DateTime end, string adjustedFrom, string? notes);
}
