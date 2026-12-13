using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IBrandService
{
    Task<IEnumerable<BrandDto>> GetAllAsync();
    Task<BrandDto?> GetByIdAsync(int id);
    Task<IEnumerable<BrandDto>> SearchAsync(string term);
    Task<BrandDto> CreateAsync(CreateBrandDto dto);
    Task UpdateAsync(int id, CreateBrandDto dto);
    Task DeleteAsync(int id);
}
