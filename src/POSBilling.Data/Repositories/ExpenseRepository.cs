using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Repositories;

public class ExpenseRepository : IExpenseRepository
{
    private readonly POSBillingDbContext _context;

    public ExpenseRepository(POSBillingDbContext context) => _context = context;

    public async Task<IEnumerable<Expense>> GetByDateRangeAsync(DateTime start, DateTime end)
        => await _context.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDate >= start && e.ExpenseDate <= end)
            .OrderByDescending(e => e.ExpenseDate)
            .ToListAsync();

    public async Task<Expense?> GetByIdAsync(int id)
        => await _context.Expenses.FindAsync(id);

    public async Task<IEnumerable<Expense>> SearchAsync(string term)
        => await _context.Expenses
            .AsNoTracking()
            .Where(e => e.Description.Contains(term) || e.Category.Contains(term))
            .OrderByDescending(e => e.ExpenseDate)
            .ToListAsync();

    public async Task<Expense> AddAsync(Expense expense)
    {
        _context.Expenses.Add(expense);
        await _context.SaveChangesAsync();
        return expense;
    }

    public async Task UpdateAsync(Expense expense)
    {
        _context.Expenses.Update(expense);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var expense = await _context.Expenses.FindAsync(id);
        if (expense != null)
        {
            _context.Expenses.Remove(expense);
            await _context.SaveChangesAsync();
        }
    }

    public async Task<int> AdjustExpensesAsync(DateTime start, DateTime end, string adjustedFrom, string? notes)
    {
        var unadjusted = await _context.Expenses
            .Where(e => e.ExpenseDate >= start && e.ExpenseDate <= end && !e.IsAdjusted)
            .ToListAsync();

        foreach (var exp in unadjusted)
        {
            exp.IsAdjusted = true;
            exp.AdjustedFrom = adjustedFrom;
            exp.AdjustedAt = DateTime.Now;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                exp.Notes = string.IsNullOrWhiteSpace(exp.Notes)
                    ? $"[Adjusted from {adjustedFrom}: {notes}]"
                    : $"{exp.Notes} | [Adjusted from {adjustedFrom}: {notes}]";
            }
            else
            {
                exp.Notes = string.IsNullOrWhiteSpace(exp.Notes)
                    ? $"[Adjusted from {adjustedFrom} on {DateTime.Now:dd MMM yyyy}]"
                    : $"{exp.Notes} | [Adjusted from {adjustedFrom}]";
            }
        }

        await _context.SaveChangesAsync();
        return unadjusted.Count;
    }
}
