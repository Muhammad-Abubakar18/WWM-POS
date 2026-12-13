using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public interface ISupplierRepository : IRepository<Supplier>
{
    Task<IEnumerable<Supplier>> GetSuppliersWithPurchasesAsync();
    Task<Supplier?> GetSupplierWithPurchasesByIdAsync(int id);
}
