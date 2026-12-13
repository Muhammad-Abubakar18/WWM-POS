using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Repositories;

public class SupplierRepository : Repository<Supplier>, ISupplierRepository
{
    public SupplierRepository(POSBillingDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<Supplier>> GetSuppliersWithPurchasesAsync()
    {
        return await _context.Suppliers
            .AsNoTracking()
            .Include(s => s.Purchases)
            .ToListAsync();
    }

    public async Task<Supplier?> GetSupplierWithPurchasesByIdAsync(int id)
    {
        return await _context.Suppliers
            .AsNoTracking()
            .Include(s => s.Purchases)
            .FirstOrDefaultAsync(s => s.Id == id);
    }
}
