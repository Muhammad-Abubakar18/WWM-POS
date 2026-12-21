using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;

namespace POSBilling.Business.Services;

public class SalesmanService : ISalesmanService
{
    private readonly ISalesmanRepository _salesmanRepo;

    public SalesmanService(ISalesmanRepository salesmanRepo) => _salesmanRepo = salesmanRepo;

    public async Task<IEnumerable<SalesmanDto>> GetAllAsync()
    {
        var list = await _salesmanRepo.GetAllAsync();
        return list.Select(ToDto);
    }

    public async Task<SalesmanDto?> GetByIdAsync(int id)
    {
        var s = await _salesmanRepo.GetByIdAsync(id);
        return s is null ? null : ToDto(s);
    }

    public async Task<IEnumerable<SalesmanDto>> SearchAsync(string term)
    {
        var list = await _salesmanRepo.SearchAsync(term);
        return list.Select(ToDto);
    }

    public async Task<SalesmanDto> CreateAsync(CreateSalesmanDto dto)
    {
        var s = new Salesman
        {
            Name = dto.Name.Trim(),
            Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim(),
            CommissionRate = dto.CommissionRate,
            CommissionBasis = dto.CommissionBasis,
            MonthlySalary = dto.MonthlySalary,
            IsActive = true,
            CreatedAt = DateTime.Now
        };
        var created = await _salesmanRepo.AddAsync(s);
        return ToDto(created);
    }

    public async Task UpdateAsync(int id, CreateSalesmanDto dto)
    {
        var s = await _salesmanRepo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Salesman {id} not found.");

        s.Name = dto.Name.Trim();
        s.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        s.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
        s.CommissionRate = dto.CommissionRate;
        s.CommissionBasis = dto.CommissionBasis;
        s.MonthlySalary = dto.MonthlySalary;

        await _salesmanRepo.UpdateAsync(s);
    }

    public async Task DeleteAsync(int id)
    {
        var s = await _salesmanRepo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Salesman {id} not found.");
        s.IsActive = false;
        await _salesmanRepo.UpdateAsync(s);
    }

    private static SalesmanDto ToDto(Salesman s) => new(
        s.Id, s.Name, s.Phone, s.Email, s.CommissionRate,
        s.IsActive, s.Sales.Count(x => x.Status != POSBilling.Common.Enums.SaleStatus.Cancelled &&
                                       x.Status != POSBilling.Common.Enums.SaleStatus.Returned),
        s.CommissionBasis,
        s.MonthlySalary
    );
}
