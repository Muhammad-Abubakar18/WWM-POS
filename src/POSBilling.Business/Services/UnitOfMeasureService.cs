using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Business.Services;

public class UnitOfMeasureService : IUnitOfMeasureService
{
    private readonly IUnitOfMeasureRepository _repo;
    private readonly POSBillingDbContext _dbContext;

    public UnitOfMeasureService(IUnitOfMeasureRepository repo, POSBillingDbContext dbContext)
    {
        _repo = repo;
        _dbContext = dbContext;
    }

    public async Task<IEnumerable<UnitOfMeasureDto>> GetAllAsync()
    {
        var units = await _repo.GetAllAsync();
        var productCounts = await _dbContext.Products
            .Where(p => p.IsActive && !string.IsNullOrEmpty(p.Unit))
            .GroupBy(p => p.Unit.ToLower())
            .Select(g => new { UnitKey = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UnitKey, x => x.Count);

        return units.Select(u =>
        {
            var count = 0;
            if (!string.IsNullOrEmpty(u.Symbol) && productCounts.TryGetValue(u.Symbol.ToLower(), out var symCount))
                count += symCount;
            if (productCounts.TryGetValue(u.Name.ToLower(), out var nameCount))
                count += nameCount;

            return new UnitOfMeasureDto(u.Id, u.Name, u.Symbol, u.Description, u.IsActive, count);
        });
    }

    public async Task<UnitOfMeasureDto?> GetByIdAsync(int id)
    {
        var u = await _repo.GetByIdAsync(id);
        if (u is null) return null;

        var count = await _dbContext.Products
            .CountAsync(p => p.IsActive && (p.Unit == u.Symbol || p.Unit == u.Name));

        return new UnitOfMeasureDto(u.Id, u.Name, u.Symbol, u.Description, u.IsActive, count);
    }

    public async Task<IEnumerable<UnitOfMeasureDto>> SearchAsync(string term)
    {
        var units = await _repo.SearchAsync(term);
        return units.Select(u => new UnitOfMeasureDto(u.Id, u.Name, u.Symbol, u.Description, u.IsActive, 0));
    }

    public async Task<UnitOfMeasureDto> CreateAsync(CreateUnitOfMeasureDto dto)
    {
        var unit = new UnitOfMeasure
        {
            Name = dto.Name.Trim(),
            Symbol = string.IsNullOrWhiteSpace(dto.Symbol) ? dto.Name.Trim() : dto.Symbol.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        var created = await _repo.AddAsync(unit);
        return new UnitOfMeasureDto(created.Id, created.Name, created.Symbol, created.Description, created.IsActive, 0);
    }

    public async Task UpdateAsync(int id, CreateUnitOfMeasureDto dto)
    {
        var unit = await _repo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Unit {id} not found.");

        unit.Name = dto.Name.Trim();
        unit.Symbol = string.IsNullOrWhiteSpace(dto.Symbol) ? dto.Name.Trim() : dto.Symbol.Trim();
        unit.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();

        await _repo.UpdateAsync(unit);
    }

    public async Task DeleteAsync(int id)
    {
        var unit = await _repo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Unit {id} not found.");

        unit.IsActive = false;
        await _repo.UpdateAsync(unit);
    }
}
