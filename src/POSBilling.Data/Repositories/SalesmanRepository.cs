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
        var tracked = _context.Salesmen.Local.FirstOrDefault(s => s.Id == salesman.Id);
        if (tracked != null)
        {
            tracked.Name = salesman.Name;
            tracked.Phone = salesman.Phone;
            tracked.Email = salesman.Email;
            tracked.CommissionRate = salesman.CommissionRate;
            tracked.CommissionBasis = salesman.CommissionBasis;
            tracked.IsActive = salesman.IsActive;
        }
        else
        {
            salesman.Sales = new List<Sale>();
            _context.Attach(salesman);
            _context.Entry(salesman).State = EntityState.Modified;
        }
        await _context.SaveChangesAsync();
    }
}
