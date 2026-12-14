using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Repositories;

public class ProductRepository : Repository<Product>, IProductRepository
{
    public ProductRepository(POSBillingDbContext context) : base(context) { }

    public async Task<Product?> GetByBarcodeAsync(string barcode)
        => await _dbSet.Include(p => p.Category)
                       .Include(p => p.ProductVariants)
                       .FirstOrDefaultAsync(p => p.IsActive &&
                           (p.Barcode == barcode || p.ProductVariants.Any(v => v.IsActive && v.Sku == barcode)));

    public override async Task<Product?> GetByIdAsync(int id)
        => await _dbSet.Include(p => p.Category)
                       .Include(p => p.ProductVariants)
                       .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);

    public async Task<Product?> GetByIdIncludingInactiveAsync(int id)
        => await _dbSet.Include(p => p.Category)
                       .Include(p => p.ProductVariants)
                       .FirstOrDefaultAsync(p => p.Id == id);

    public override async Task<IEnumerable<Product>> GetAllAsync()
        => await _dbSet.AsNoTracking()
                       .Include(p => p.Category)
                       .Include(p => p.ProductVariants)
                       .Where(p => p.IsActive)
                       .OrderBy(p => p.Name)
                       .ToListAsync();

    public async Task<IEnumerable<Product>> GetAllIncludingInactiveAsync()
        => await _dbSet.AsNoTracking()
                       .Include(p => p.Category)
                       .Include(p => p.ProductVariants)
                       .OrderBy(p => p.Name)
                       .ToListAsync();

    public async Task<IEnumerable<Product>> GetByCategoryAsync(int categoryId)
        => await _dbSet.AsNoTracking()
                       .Include(p => p.ProductVariants)
                       .Where(p => p.CategoryId == categoryId && p.IsActive).ToListAsync();

    public async Task<IEnumerable<Product>> GetLowStockProductsAsync()
        => await _dbSet.AsNoTracking()
                       .Include(p => p.ProductVariants)
                       .Where(p => p.CurrentStock <= p.MinimumStock && p.IsActive).ToListAsync();

    public async Task<IEnumerable<Product>> SearchAsync(string searchTerm)
        => await _dbSet.AsNoTracking()
                       .Include(p => p.Category)
                       .Include(p => p.ProductVariants)
                       .Where(p => p.IsActive &&
                                   (p.Name.Contains(searchTerm) ||
                                    (p.Barcode != null && p.Barcode.Contains(searchTerm)) ||
                                    p.ProductVariants.Any(v => v.Sku != null && v.Sku.Contains(searchTerm))))
                       .ToListAsync();

    public async Task HardDeleteAsync(int id)
    {
        var product = await _dbSet
            .Include(p => p.ProductVariants)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product != null)
        {
            if (product.ProductVariants != null && product.ProductVariants.Any())
            {
                _context.ProductVariants.RemoveRange(product.ProductVariants);
            }

            var inventories = await _context.Inventories.Where(i => i.ProductId == id).ToListAsync();
            if (inventories.Any())
            {
                _context.Inventories.RemoveRange(inventories);
            }

            _dbSet.Remove(product);
            await _context.SaveChangesAsync();
        }
    }
}
