using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Repositories;

public class UnitOfMeasureRepository : IUnitOfMeasureRepository
{
    private readonly POSBillingDbContext _context;

    public UnitOfMeasureRepository(POSBillingDbContext context) => _context = context;

    public async Task<IEnumerable<UnitOfMeasure>> GetAllAsync()
        => await _context.UnitsOfMeasure
            .Where(u => u.IsActive)
            .OrderBy(u => u.Name)
            .ToListAsync();

    public async Task<UnitOfMeasure?> GetByIdAsync(int id)
        => await _context.UnitsOfMeasure.FindAsync(id);

    public async Task<UnitOfMeasure?> GetByNameOrSymbolAsync(string term)
    {
        var clean = term.Trim().ToLower();
        return await _context.UnitsOfMeasure
            .FirstOrDefaultAsync(u => u.IsActive && (u.Name.ToLower() == clean || (u.Symbol != null && u.Symbol.ToLower() == clean)));
    }

    public async Task<IEnumerable<UnitOfMeasure>> SearchAsync(string term)
    {
        var clean = term.Trim().ToLower();
        return await _context.UnitsOfMeasure
            .Where(u => u.IsActive && (u.Name.ToLower().Contains(clean) || (u.Symbol != null && u.Symbol.ToLower().Contains(clean))))
            .OrderBy(u => u.Name)
            .ToListAsync();
    }

    public async Task<UnitOfMeasure> AddAsync(UnitOfMeasure unit)
    {
        _context.UnitsOfMeasure.Add(unit);
        await _context.SaveChangesAsync();
        return unit;
    }

    public async Task UpdateAsync(UnitOfMeasure unit)
    {
        _context.UnitsOfMeasure.Update(unit);
        await _context.SaveChangesAsync();
    }
}
