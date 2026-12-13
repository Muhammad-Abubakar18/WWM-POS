using System.Collections.Generic;
using System.Threading.Tasks;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IExchangeService
{
    Task<IEnumerable<ExchangeDto>> GetAllAsync();
    Task<ExchangeDto?> GetByIdAsync(int id);
    Task<IEnumerable<ExchangeDto>> GetByCustomerAsync(int customerId);
    Task<ExchangeDto> ProcessExchangeAsync(CreateExchangeDto dto);
    Task<List<ExchangeDto>> ProcessMultiExchangeAsync(CreateMultiExchangeDto dto);
    Task<ExchangeDto> ProcessReturnAsync(int originalSaleItemId, int originalProductId, int? customerId, int? userId, int quantity, decimal originalUnitPrice, string? notes = null);
}
