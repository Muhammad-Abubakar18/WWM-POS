using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Repositories;

public class BrandRepository : IBrandRepository
{
    private readonly POSBillingDbContext _context;

    public BrandRepository(POSBillingDbContext context) => _context = context;

    public async Task<IEnumerable<Brand>> GetAllAsync()
        => await _context.Brands
            .AsNoTracking()
            .Where(b => b.IsActive)
            .OrderBy(b => b.Name)
            .ToListAsync();

    public async Task<Brand?> GetByIdAsync(int id)
        => await _context.Brands.FindAsync(id);

    public async Task<IEnumerable<Brand>> SearchAsync(string term)
        => await _context.Brands
            .AsNoTracking()
            .Where(b => b.IsActive && b.Name.Contains(term))
            .OrderBy(b => b.Name)
            .ToListAsync();

    public async Task<Brand> AddAsync(Brand brand)
    {
        _context.Brands.Add(brand);
        await _context.SaveChangesAsync();
        return brand;
    }

    public async Task UpdateAsync(Brand brand)
    {
        _context.Brands.Update(brand);
        await _context.SaveChangesAsync();
    }
}
