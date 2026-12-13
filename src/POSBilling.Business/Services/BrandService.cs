using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;

namespace POSBilling.Business.Services;

public class BrandService : IBrandService
{
    private readonly IBrandRepository _brandRepo;

    public BrandService(IBrandRepository brandRepo) => _brandRepo = brandRepo;

    public async Task<IEnumerable<BrandDto>> GetAllAsync()
    {
        var brands = await _brandRepo.GetAllAsync();
        return brands.Select(ToDto);
    }

    public async Task<BrandDto?> GetByIdAsync(int id)
    {
        var b = await _brandRepo.GetByIdAsync(id);
        return b is null ? null : ToDto(b);
    }

    public async Task<IEnumerable<BrandDto>> SearchAsync(string term)
    {
        var brands = await _brandRepo.SearchAsync(term);
        return brands.Select(ToDto);
    }

    public async Task<BrandDto> CreateAsync(CreateBrandDto dto)
    {
        var brand = new Brand
        {
            Name = dto.Name.Trim(),
            Country = string.IsNullOrWhiteSpace(dto.Country) ? null : dto.Country.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            IsActive = true,
            CreatedAt = DateTime.Now
        };
        var created = await _brandRepo.AddAsync(brand);
        return ToDto(created);
    }

    public async Task UpdateAsync(int id, CreateBrandDto dto)
    {
        var brand = await _brandRepo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Brand {id} not found.");

        brand.Name = dto.Name.Trim();
        brand.Country = string.IsNullOrWhiteSpace(dto.Country) ? null : dto.Country.Trim();
        brand.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();

        await _brandRepo.UpdateAsync(brand);
    }

    public async Task DeleteAsync(int id)
    {
        var brand = await _brandRepo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Brand {id} not found.");
        brand.IsActive = false;
        await _brandRepo.UpdateAsync(brand);
    }

    private static BrandDto ToDto(Brand b) => new(
        b.Id, b.Name, b.Country, b.Description,
        b.IsActive, b.Products.Count(p => p.IsActive)
    );
}
