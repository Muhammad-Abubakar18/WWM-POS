using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IUnitOfMeasureService
{
    Task<IEnumerable<UnitOfMeasureDto>> GetAllAsync();
    Task<UnitOfMeasureDto?> GetByIdAsync(int id);
    Task<IEnumerable<UnitOfMeasureDto>> SearchAsync(string term);
    Task<UnitOfMeasureDto> CreateAsync(CreateUnitOfMeasureDto dto);
    Task UpdateAsync(int id, CreateUnitOfMeasureDto dto);
    Task DeleteAsync(int id);
}
