using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Repositories;

public class SalesmanRepository : ISalesmanRepository
{
    private readonly POSBillingDbContext _context;

    public SalesmanRepository(POSBillingDbContext context) => _context = context;

    public async Task<IEnumerable<Salesman>> GetAllAsync()
        => await _context.Salesmen
            .AsNoTracking()
            .Include(s => s.Sales)
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .ToListAsync();

    public async Task<Salesman?> GetByIdAsync(int id)
        => await _context.Salesmen
            .AsNoTracking()
            .Include(s => s.Sales)
            .FirstOrDefaultAsync(s => s.Id == id);

    public async Task<IEnumerable<Salesman>> SearchAsync(string term)
        => await _context.Salesmen
            .AsNoTracking()
            .Include(s => s.Sales)
            .Where(s => s.IsActive && (s.Name.Contains(term) || s.Phone!.Contains(term)))
            .OrderBy(s => s.Name)
            .ToListAsync();

    public async Task<Salesman> AddAsync(Salesman salesman)
    {
        _context.Salesmen.Add(salesman);
        await _context.SaveChangesAsync();
        return salesman;
    }

    public async Task UpdateAsync(Salesman salesman)
    {
        _context.Salesmen.Update(salesman);
        await _context.SaveChangesAsync();
    }
}
