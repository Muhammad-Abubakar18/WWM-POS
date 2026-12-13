using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Business.Services;

public class InventoryService : IInventoryService
{
    private readonly IProductRepository _productRepo;
    private readonly POSBillingDbContext _context;

    public InventoryService(IProductRepository productRepo, POSBillingDbContext context)
    {
        _productRepo = productRepo;
        _context = context;
    }

    public async Task StockInAsync(int productId, int quantity, string? notes, int userId, int? variantId = null)
    {
        var product = await _productRepo.GetByIdAsync(productId)
            ?? throw new KeyNotFoundException($"Product {productId} not found.");

        ProductVariant? variant = null;
        if (variantId.HasValue && variantId.Value > 0)
        {
            variant = await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId.Value && v.ProductId == productId);
            if (variant != null)
            {
                variant.CurrentStock += quantity;
            }
        }

        var activeVariants = await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();
        var before = product.CurrentStock;
        if (activeVariants.Count > 0)
        {
            product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
        }
        else
        {
            product.CurrentStock += quantity;
        }
        await _productRepo.UpdateAsync(product);

        var refText = variant != null ? $"StockIn ({(variant.Color ?? "")} {(variant.Size ?? "")})".Trim() : null;

        _context.Inventories.Add(new Inventory
        {
            ProductId = productId,
            MovementType = StockMovementType.StockIn,
            Quantity = quantity,
            StockBefore = before,
            StockAfter = product.CurrentStock,
            Notes = notes,
            Reference = refText,
            UserId = userId,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
    }

    public async Task StockOutAsync(int productId, int quantity, string? notes, int userId, int? variantId = null)
    {
        var product = await _productRepo.GetByIdAsync(productId)
            ?? throw new KeyNotFoundException($"Product {productId} not found.");

        ProductVariant? variant = null;
        if (variantId.HasValue && variantId.Value > 0)
        {
            variant = await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId.Value && v.ProductId == productId);
            if (variant != null)
            {
                if (variant.CurrentStock < quantity)
                    throw new InvalidOperationException($"Insufficient stock for variant ({(variant.Color ?? "")} {(variant.Size ?? "")}). Available: {variant.CurrentStock}.");

                variant.CurrentStock -= quantity;
            }
        }
        else
        {
            if (product.CurrentStock < quantity)
                throw new InvalidOperationException("Insufficient total stock.");
        }

        var activeVariants = await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();
        var before = product.CurrentStock;
        if (activeVariants.Count > 0)
        {
            product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
        }
        else
        {
            product.CurrentStock -= quantity;
        }
        await _productRepo.UpdateAsync(product);

        var refText = variant != null ? $"StockOut ({(variant.Color ?? "")} {(variant.Size ?? "")})".Trim() : null;

        _context.Inventories.Add(new Inventory
        {
            ProductId = productId,
            MovementType = StockMovementType.StockOut,
            Quantity = quantity,
            StockBefore = before,
            StockAfter = product.CurrentStock,
            Notes = notes,
            Reference = refText,
            UserId = userId,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
    }

    public async Task AdjustStockAsync(int productId, int newStock, string? notes, int userId, int? variantId = null)
    {
        var product = await _productRepo.GetByIdAsync(productId)
            ?? throw new KeyNotFoundException($"Product {productId} not found.");

        int before = product.CurrentStock;

        ProductVariant? variant = null;
        if (variantId.HasValue && variantId.Value > 0)
        {
            variant = await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId.Value && v.ProductId == productId);
            if (variant != null)
            {
                variant.CurrentStock = newStock;
            }
        }

        var activeVariants = await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();
        if (activeVariants.Count > 0)
        {
            product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
        }
        else
        {
            product.CurrentStock = newStock;
        }

        await _productRepo.UpdateAsync(product);

        var refText = variant != null ? $"Adjustment ({(variant.Color ?? "")} {(variant.Size ?? "")})".Trim() : null;

        _context.Inventories.Add(new Inventory
        {
            ProductId = productId,
            MovementType = StockMovementType.Adjustment,
            Quantity = Math.Abs(product.CurrentStock - before),
            StockBefore = before,
            StockAfter = product.CurrentStock,
            Notes = notes,
            Reference = refText,
            UserId = userId,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<InventoryDto>> GetHistoryAsync(int productId)
    {
        return await _context.Inventories
            .Include(i => i.Product)
            .Where(i => i.ProductId == productId)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new InventoryDto(
                i.Id, i.ProductId, i.Product!.Name,
                i.MovementType, i.Quantity,
                i.StockBefore, i.StockAfter,
                i.Notes, i.CreatedAt))
            .ToListAsync();
    }

    public async Task<IEnumerable<ProductDto>> GetLowStockAsync()
    {
        var products = await _productRepo.GetLowStockProductsAsync();
        return products.Select(p => new ProductDto(
            p.Id, p.Name, p.Barcode, p.Description,
            p.CategoryId, p.Category?.Name,
            p.BrandId, p.Brand?.Name,
            p.Size, p.Color, p.Sport, p.Material, p.Gender,
            p.ParentProductId, p.WarrantyDays,
            p.PurchasePrice, p.SellingPrice,
            p.CurrentStock, p.MinimumStock,
            p.ImagePath, p.IsActive));
    }

    public async Task<bool> DeleteHistoryAsync(int inventoryId)
    {
        var item = await _context.Inventories.FindAsync(inventoryId);
        if (item == null) return false;

        _context.Inventories.Remove(item);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<int> ClearHistoryAsync(int productId)
    {
        var items = await _context.Inventories
            .Where(i => i.ProductId == productId)
            .ToListAsync();

        if (!items.Any()) return 0;

        _context.Inventories.RemoveRange(items);
        await _context.SaveChangesAsync();
        return items.Count;
    }
}
