using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;

namespace POSBilling.Business.Services;

public class ExpenseService : IExpenseService
{
    private readonly IExpenseRepository _expenseRepo;

    public ExpenseService(IExpenseRepository expenseRepo) => _expenseRepo = expenseRepo;

    public async Task<IEnumerable<ExpenseDto>> GetByDateRangeAsync(DateTime start, DateTime end)
    {
        var list = await _expenseRepo.GetByDateRangeAsync(start, end);
        return list.Select(ToDto);
    }

    public async Task<ExpenseDto?> GetByIdAsync(int id)
    {
        var e = await _expenseRepo.GetByIdAsync(id);
        return e is null ? null : ToDto(e);
    }

    public async Task<IEnumerable<ExpenseDto>> SearchAsync(string term)
    {
        var list = await _expenseRepo.SearchAsync(term);
        return list.Select(ToDto);
    }

    public async Task<ExpenseDto> CreateAsync(CreateExpenseDto dto)
    {
        var e = new Expense
        {
            Description = dto.Description.Trim(),
            Category = dto.Category.Trim(),
            Amount = dto.Amount,
            ExpenseDate = dto.ExpenseDate,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            IsAdjusted = false,
            CreatedAt = DateTime.Now
        };
        var created = await _expenseRepo.AddAsync(e);
        return ToDto(created);
    }

    public async Task UpdateAsync(int id, CreateExpenseDto dto)
    {
        var e = await _expenseRepo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Expense {id} not found.");

        e.Description = dto.Description.Trim();
        e.Category = dto.Category.Trim();
        e.Amount = dto.Amount;
        e.ExpenseDate = dto.ExpenseDate;
        e.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

        await _expenseRepo.UpdateAsync(e);
    }

    public async Task DeleteAsync(int id)
    {
        await _expenseRepo.DeleteAsync(id);
    }

    public async Task<int> AdjustExpensesAsync(DateTime start, DateTime end, string adjustedFrom, string? notes)
    {
        return await _expenseRepo.AdjustExpensesAsync(start, end, adjustedFrom, notes);
    }

    private static ExpenseDto ToDto(Expense e) => new(
        e.Id, e.Description, e.Category, e.Amount,
        e.ExpenseDate, e.Notes, e.IsAdjusted, e.AdjustedFrom, e.AdjustedAt, e.CreatedAt
    );
}
