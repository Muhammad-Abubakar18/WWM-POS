using System.Collections.Generic;
using System.Threading.Tasks;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface ICustomerService
{
    Task<IEnumerable<CustomerDto>> GetAllAsync(bool includeInactive = false);
    Task<CustomerDto?> GetByIdAsync(int id);
    Task<CustomerDto?> GetByPhoneAsync(string phone);
    Task<CustomerDto> CreateAsync(CreateCustomerDto dto);
    Task<CustomerDto> UpdateAsync(UpdateCustomerDto dto);
    Task<bool> DeleteAsync(int id);
    Task<bool> PermanentDeleteAsync(int id);
    Task<bool> ToggleStatusAsync(int id);
    Task<CustomerDto> FindOrCreateAsync(string name, string? phone, string? email = null, string? address = null, decimal purchaseAmount = 0);
    Task<CustomerLedgerDto?> GetCustomerLedgerAsync(int customerId, DateTime? fromDate = null, DateTime? toDate = null);
    Task<List<CustomerReceivableSummaryDto>> GetCreditReceivablesSummaryAsync();
}
