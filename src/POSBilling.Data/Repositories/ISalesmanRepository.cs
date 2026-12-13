using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public interface ISalesmanRepository
{
    Task<IEnumerable<Salesman>> GetAllAsync();
    Task<Salesman?> GetByIdAsync(int id);
    Task<IEnumerable<Salesman>> SearchAsync(string term);
    Task<Salesman> AddAsync(Salesman salesman);
    Task UpdateAsync(Salesman salesman);
}
