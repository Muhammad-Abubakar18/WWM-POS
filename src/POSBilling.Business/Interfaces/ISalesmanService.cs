using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface ISalesmanService
{
    Task<IEnumerable<SalesmanDto>> GetAllAsync();
    Task<SalesmanDto?> GetByIdAsync(int id);
    Task<IEnumerable<SalesmanDto>> SearchAsync(string term);
    Task<SalesmanDto> CreateAsync(CreateSalesmanDto dto);
    Task UpdateAsync(int id, CreateSalesmanDto dto);
    Task DeleteAsync(int id);
}
