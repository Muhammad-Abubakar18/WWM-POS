using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public interface IExchangeRepository
{
    Task<IEnumerable<Exchange>> GetAllAsync();
    Task<Exchange?> GetByIdAsync(int id);
    Task<IEnumerable<Exchange>> GetByCustomerAsync(int customerId);
    Task<Exchange> AddAsync(Exchange exchange);
}
