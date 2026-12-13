using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public interface IUnitOfMeasureRepository
{
    Task<IEnumerable<UnitOfMeasure>> GetAllAsync();
    Task<UnitOfMeasure?> GetByIdAsync(int id);
    Task<UnitOfMeasure?> GetByNameOrSymbolAsync(string term);
    Task<IEnumerable<UnitOfMeasure>> SearchAsync(string term);
    Task<UnitOfMeasure> AddAsync(UnitOfMeasure unit);
    Task UpdateAsync(UnitOfMeasure unit);
}
