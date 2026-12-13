using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public interface IBrandRepository
{
    Task<IEnumerable<Brand>> GetAllAsync();
    Task<Brand?> GetByIdAsync(int id);
    Task<IEnumerable<Brand>> SearchAsync(string term);
    Task<Brand> AddAsync(Brand brand);
    Task UpdateAsync(Brand brand);
}
