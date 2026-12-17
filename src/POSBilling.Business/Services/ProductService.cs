using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Business.Mappers;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;

namespace POSBilling.Business.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepo;
    private readonly ICategoryRepository? _categoryRepo;
    private readonly IBrandRepository? _brandRepo;
    private readonly POSBillingDbContext? _context;

    public ProductService(
        IProductRepository productRepo,
        ICategoryRepository? categoryRepo = null,
        IBrandRepository? brandRepo = null,
        POSBillingDbContext? context = null)
    {
        _productRepo = productRepo;
        _categoryRepo = categoryRepo;
        _brandRepo = brandRepo;
        _context = context;
    }

    public async Task<IEnumerable<ProductDto>> GetAllAsync()
    {
        var products = await _productRepo.GetAllAsync();
        return products.Select(ToDto);
    }

    public async Task<ProductDto?> GetByIdAsync(int id)
    {
        var p = await _productRepo.GetByIdAsync(id);
        return p is null ? null : ToDto(p);
    }

    public async Task<ProductDto?> GetByBarcodeAsync(string barcode)
    {
        var p = await _productRepo.GetByBarcodeAsync(barcode);
        return p is null ? null : ToDto(p);
    }

    public async Task<IEnumerable<ProductDto>> SearchAsync(string searchTerm)
    {
        var results = await _productRepo.SearchAsync(searchTerm);
        return results.Select(ToDto);
    }


    public async Task<ProductDto> CreateAsync(CreateProductDto dto)
    {
        if (dto.SellingPrice <= dto.PurchasePrice)
        {
            throw new InvalidOperationException($"Selling price ({dto.SellingPrice:N0}) must be greater than purchase price ({dto.PurchasePrice:N0}).");
        }

        if (_categoryRepo != null)
        {
            var category = await _categoryRepo.GetByIdAsync(dto.CategoryId);
            if (category == null)
            {
                throw new InvalidOperationException($"The selected Category (ID: {dto.CategoryId}) does not exist. Please select a valid category.");
            }
        }

        int? validBrandId = null;
        if (dto.BrandId.HasValue && dto.BrandId.Value > 0)
        {
            if (_brandRepo != null)
            {
                var brand = await _brandRepo.GetByIdAsync(dto.BrandId.Value);
                if (brand != null)
                {
                    validBrandId = dto.BrandId.Value;
                }
            }
            else
            {
                validBrandId = dto.BrandId.Value;
            }
        }

        int? validParentProductId = (dto.ParentProductId.HasValue && dto.ParentProductId.Value > 0) ? dto.ParentProductId.Value : null;

        var product = new Product
        {
            Name = dto.Name,
            Barcode = dto.Barcode,
            Description = dto.Description,
            CategoryId = dto.CategoryId,
            BrandId = validBrandId,
            Size = dto.Size,
            Color = dto.Color,
            Sport = dto.Sport,
            Material = dto.Material,
            Gender = dto.Gender,
            ParentProductId = validParentProductId,
            WarrantyDays = dto.WarrantyDays,
            PurchasePrice = dto.PurchasePrice,
            SellingPrice = dto.SellingPrice,
            Unit = dto.Unit ?? "Pcs",
            CurrentStock = dto.Variants != null && dto.Variants.Count > 0 ? dto.Variants.Sum(v => v.CurrentStock) : Math.Max(0, dto.CurrentStock),
            MinimumStock = dto.MinimumStock >= 0 ? dto.MinimumStock : 5,
            ImagePath = dto.ImagePath,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        if (dto.Variants != null && dto.Variants.Count > 0)
        {
            foreach (var v in dto.Variants)
            {
                product.ProductVariants.Add(new ProductVariant
                {
                    Size = v.Size,
                    Color = v.Color,
                    Sku = v.Sku,
                    CurrentStock = v.CurrentStock,
                    MinimumStock = v.MinimumStock,
                    AdditionalPrice = v.AdditionalPrice,
                    PurchasePrice = v.PurchasePrice,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                });
            }
            product.CurrentStock = dto.Variants.Sum(v => v.CurrentStock);
        }

        var created = await _productRepo.AddAsync(product);
        return ToDto(created);
    }

    public async Task UpdateAsync(int id, CreateProductDto dto)
    {
        if (dto.SellingPrice <= dto.PurchasePrice)
        {
            throw new InvalidOperationException($"Selling price ({dto.SellingPrice:N0}) must be greater than purchase price ({dto.PurchasePrice:N0}).");
        }

        var product = await _productRepo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");

        if (_categoryRepo != null)
        {
            var category = await _categoryRepo.GetByIdAsync(dto.CategoryId);
            if (category == null)
            {
                throw new InvalidOperationException($"The selected Category (ID: {dto.CategoryId}) does not exist. Please select a valid category.");
            }
        }

        int? validBrandId = null;
        if (dto.BrandId.HasValue && dto.BrandId.Value > 0)
        {
            if (_brandRepo != null)
            {
                var brand = await _brandRepo.GetByIdAsync(dto.BrandId.Value);
                if (brand != null)
                {
                    validBrandId = dto.BrandId.Value;
                }
            }
            else
            {
                validBrandId = dto.BrandId.Value;
            }
        }

        int? validParentProductId = (dto.ParentProductId.HasValue && dto.ParentProductId.Value > 0) ? dto.ParentProductId.Value : null;

        product.Name = dto.Name;
        product.Barcode = dto.Barcode;
        product.Description = dto.Description;
        product.CategoryId = dto.CategoryId;
        product.BrandId = validBrandId;
        product.Size = dto.Size;
        product.Color = dto.Color;
        product.Sport = dto.Sport;
        product.Material = dto.Material;
        product.Gender = dto.Gender;
        product.ParentProductId = validParentProductId;
        product.WarrantyDays = dto.WarrantyDays;
        product.PurchasePrice = dto.PurchasePrice;
        product.SellingPrice = dto.SellingPrice;
        product.Unit = dto.Unit ?? "Pcs";
        product.ImagePath = dto.ImagePath;
        product.MinimumStock = dto.MinimumStock >= 0 ? dto.MinimumStock : product.MinimumStock;
        if (dto.Variants == null || dto.Variants.Count == 0)
        {
            product.CurrentStock = Math.Max(0, dto.CurrentStock);
        }
        product.UpdatedAt = DateTime.Now;

        if (dto.Variants != null)
        {
            var existingVariants = product.ProductVariants.ToList();
            
            // Inactivate or update existing variants
            foreach (var ev in existingVariants)
            {
                var matchingDto = dto.Variants.FirstOrDefault(v => v.Id.HasValue && v.Id.Value == ev.Id);
                if (matchingDto == null)
                {
                    ev.IsActive = false;
                }
                else
                {
                    ev.Size = matchingDto.Size;
                    ev.Color = matchingDto.Color;
                    ev.Sku = matchingDto.Sku;
                    ev.CurrentStock = matchingDto.CurrentStock;
                    ev.MinimumStock = matchingDto.MinimumStock;
                    ev.AdditionalPrice = matchingDto.AdditionalPrice;
                    ev.PurchasePrice = matchingDto.PurchasePrice;
                    ev.IsActive = true;
                }
            }

            // Add new variants
            foreach (var nv in dto.Variants.Where(v => !v.Id.HasValue || v.Id.Value == 0))
            {
                product.ProductVariants.Add(new ProductVariant
                {
                    ProductId = product.Id,
                    Size = nv.Size,
                    Color = nv.Color,
                    Sku = nv.Sku,
                    CurrentStock = nv.CurrentStock,
                    MinimumStock = nv.MinimumStock,
                    AdditionalPrice = nv.AdditionalPrice,
                    PurchasePrice = nv.PurchasePrice,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                });
            }

            if (dto.Variants.Count > 0)
            {
                product.CurrentStock = dto.Variants.Where(v => v.CurrentStock > 0).Sum(v => v.CurrentStock);
            }
        }

        await _productRepo.UpdateAsync(product);
    }

    public async Task UpdateMinimumStockAsync(int id, int minStock)
    {
        var product = await _productRepo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");

        product.MinimumStock = minStock;
        product.UpdatedAt = DateTime.Now;

        await _productRepo.UpdateAsync(product);
    }

    public async Task DeleteAsync(int id)
    {
        var product = await _productRepo.GetByIdIncludingInactiveAsync(id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");
        product.IsActive = false; // Soft delete
        product.CurrentStock = 0; // Automatically reset quantity to zero upon deletion
        if (product.ProductVariants != null)
        {
            foreach (var variant in product.ProductVariants)
            {
                variant.CurrentStock = 0;
                variant.IsActive = false;
            }
        }
        product.UpdatedAt = DateTime.Now;
        await _productRepo.UpdateAsync(product);
    }

    public async Task HardDeleteAsync(int id)
    {
        await _productRepo.HardDeleteAsync(id);
    }

    public async Task RestoreAsync(int id)
    {
        var product = await _productRepo.GetByIdIncludingInactiveAsync(id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");
        product.IsActive = true; // Restore / Reactivate
        product.UpdatedAt = DateTime.Now;
        await _productRepo.UpdateAsync(product);
    }

    public async Task<IEnumerable<ProductDto>> GetAllIncludingInactiveAsync()
    {
        var products = await _productRepo.GetAllIncludingInactiveAsync();
        return products.Select(ToDto);
    }

    public async Task<BulkImportProductResult> BulkImportProductsAsync(BulkImportProductRequest request)
    {
        if (request.TransportChargesPerUnit < 0m)
            throw new InvalidOperationException("Transport charges cannot be negative.");
        if (request.ProfitPerUnit < 0m)
            throw new InvalidOperationException("Profit cannot be negative.");

        var errors = new List<string>();
        int insertedCount = 0;
        int updatedCount = 0;
        int skippedCount = 0;
        int createdCategoriesCount = 0;

        var transaction = _context != null ? await _context.Database.BeginTransactionAsync() : null;
        try
        {
            var existingProducts = (await _productRepo.GetAllIncludingInactiveAsync()).ToList();
            var byBarcode = new Dictionary<string, Product>(StringComparer.OrdinalIgnoreCase);
            var byNameAndPrice = new Dictionary<(string Name, decimal Price), Product>();
            var batchCreatedByNameAndPrice = new Dictionary<(string Name, decimal Price), Product>();

            foreach (var p in existingProducts)
            {
                if (!string.IsNullOrWhiteSpace(p.Barcode) && !byBarcode.ContainsKey(p.Barcode))
                    byBarcode[p.Barcode.Trim()] = p;
                if (!string.IsNullOrWhiteSpace(p.Name))
                {
                    var key = (p.Name.Trim().ToUpperInvariant(), p.PurchasePrice);
                    if (!byNameAndPrice.ContainsKey(key))
                        byNameAndPrice[key] = p;
                }
            }

            var categoryByName = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
            int defaultCategoryId = request.FallbackCategoryId ?? 0;

            if (_categoryRepo != null)
            {
                var cats = (await _categoryRepo.GetAllAsync()).ToList();
                foreach (var c in cats)
                {
                    if (!categoryByName.ContainsKey(c.Name.Trim()))
                        categoryByName[c.Name.Trim()] = c;
                }
                if (defaultCategoryId <= 0 && cats.Count > 0)
                    defaultCategoryId = cats[0].Id;
            }
            else if (_context != null)
            {
                var cats = await _context.Categories.ToListAsync();
                foreach (var c in cats)
                {
                    if (!categoryByName.ContainsKey(c.Name.Trim()))
                        categoryByName[c.Name.Trim()] = c;
                }
                if (defaultCategoryId <= 0 && cats.Count > 0)
                    defaultCategoryId = cats[0].Id;
            }

            foreach (var row in request.Rows)
            {
                if (!row.IsValid || string.IsNullOrWhiteSpace(row.Name))
                {
                    skippedCount++;
                    if (!string.IsNullOrWhiteSpace(row.ValidationError))
                        errors.Add($"Row {row.RowNumber}: {row.ValidationError}");
                    continue;
                }

                decimal finalPurchase = ExcelProductImportService.CalculateFinalPurchasePrice(
                    row.SheetPurchasePrice,
                    request.TransportChargesPerUnit);

                decimal finalSale = ExcelProductImportService.CalculateSalePrice(
                    finalPurchase,
                    request.ProfitPerUnit,
                    row.SheetSellingPrice,
                    request.UseCalculatedSalePrice);

                if (finalSale < finalPurchase)
                {
                    skippedCount++;
                    errors.Add($"Row {row.RowNumber} ({row.Name}): Sale price ({finalSale:0.##}) cannot be less than purchase price ({finalPurchase:0.##}).");
                    continue;
                }

                // Resolve category
                int categoryId = defaultCategoryId;
                if (!string.IsNullOrWhiteSpace(row.CategoryName))
                {
                    string catKey = row.CategoryName.Trim();
                    if (categoryByName.TryGetValue(catKey, out var foundCat))
                    {
                        categoryId = foundCat.Id;
                    }
                    else if (request.CreateMissingCategories)
                    {
                        var newCat = new Category
                        {
                            Name = catKey,
                            IsActive = true,
                            CreatedAt = DateTime.Now
                        };
                        if (_categoryRepo != null)
                        {
                            newCat = await _categoryRepo.AddAsync(newCat);
                        }
                        else if (_context != null)
                        {
                            _context.Categories.Add(newCat);
                            await _context.SaveChangesAsync();
                        }
                        categoryByName[catKey] = newCat;
                        categoryId = newCat.Id;
                        createdCategoriesCount++;
                        if (defaultCategoryId <= 0)
                            defaultCategoryId = categoryId;
                    }
                }

                if (categoryId <= 0)
                    throw new InvalidOperationException("No valid category is available for imported products. Please create or select a category.");

                string cleanName = row.Name.Trim();
                string? cleanBarcode = string.IsNullOrWhiteSpace(row.Barcode) ? null : row.Barcode.Trim();
                string cleanUnit = ExcelProductImportService.NormalizeUnit(row.Unit);
                int addedStock = Math.Max(0, row.Stock);

                var namePriceKey = (cleanName.ToUpperInvariant(), finalPurchase);

                // If same name & same purchase price was already created in this same batch, merge stock into it
                if (string.IsNullOrWhiteSpace(cleanBarcode) && batchCreatedByNameAndPrice.TryGetValue(namePriceKey, out var batchMatch))
                {
                    if (addedStock > 0)
                    {
                        Product targetBatch = batchMatch;
                        if (_context != null)
                        {
                            targetBatch = await _context.Products.FirstOrDefaultAsync(p => p.Id == batchMatch.Id) ?? batchMatch;
                        }
                        int stockBefore = targetBatch.CurrentStock;
                        targetBatch.CurrentStock += addedStock;
                        targetBatch.UpdatedAt = DateTime.Now;
                        if (_context != null)
                        {
                            await _context.SaveChangesAsync();
                            _context.Inventories.Add(new Inventory
                            {
                                ProductId = targetBatch.Id,
                                MovementType = StockMovementType.StockIn,
                                Quantity = addedStock,
                                StockBefore = stockBefore,
                                StockAfter = targetBatch.CurrentStock,
                                Reference = "Excel Import",
                                Notes = $"Merged duplicate row via Excel import (Stock +{addedStock})",
                                UserId = request.UserId,
                                CreatedAt = DateTime.Now
                            });
                            await _context.SaveChangesAsync();
                        }
                        else
                        {
                            await _productRepo.UpdateAsync(targetBatch);
                        }
                    }
                    continue;
                }

                Product? match = null;
                if (!string.IsNullOrWhiteSpace(cleanBarcode) && byBarcode.TryGetValue(cleanBarcode, out var byCodeMatch))
                    match = byCodeMatch;
                else if (byNameAndPrice.TryGetValue(namePriceKey, out var byNamePriceMatch))
                    match = byNamePriceMatch;

                if (match != null)
                {
                    if (request.DuplicateMode == BulkImportDuplicateMode.SkipDuplicates)
                    {
                        skippedCount++;
                        continue;
                    }

                    Product target = match;
                    if (_context != null)
                    {
                        target = await _context.Products.FirstOrDefaultAsync(p => p.Id == match.Id) ?? match;
                    }

                    int stockBefore = target.CurrentStock;
                    target.PurchasePrice = finalPurchase;
                    target.SellingPrice = finalSale;
                    target.Unit = cleanUnit;
                    target.CategoryId = categoryId;
                    target.IsActive = true;
                    target.UpdatedAt = DateTime.Now;
                    if (addedStock > 0)
                        target.CurrentStock += addedStock;

                    if (_context != null)
                    {
                        await _context.SaveChangesAsync();
                    }
                    else
                    {
                        await _productRepo.UpdateAsync(target);
                    }

                    if (addedStock > 0 && _context != null)
                    {
                        _context.Inventories.Add(new Inventory
                        {
                            ProductId = target.Id,
                            MovementType = StockMovementType.StockIn,
                            Quantity = addedStock,
                            StockBefore = stockBefore,
                            StockAfter = target.CurrentStock,
                            Reference = "Excel Import",
                            Notes = $"Updated via Excel import (Sheet: {row.SheetPurchasePrice:0.##} + Transport: {request.TransportChargesPerUnit:0.##} = {finalPurchase:0.##}, Sale: {finalSale:0.##})",
                            UserId = request.UserId,
                            CreatedAt = DateTime.Now
                        });
                        await _context.SaveChangesAsync();
                    }

                    updatedCount++;
                    continue;
                }

                string barcode = cleanBarcode ?? GenerateUniqueWwmBarcode(byBarcode);
                var newProduct = new Product
                {
                    Name = cleanName,
                    Barcode = barcode,
                    Description = row.Description,
                    CategoryId = categoryId,
                    Size = row.Size,
                    Color = row.Color,
                    PurchasePrice = finalPurchase,
                    SellingPrice = finalSale,
                    Unit = cleanUnit,
                    CurrentStock = addedStock,
                    MinimumStock = row.MinimumStock >= 0 ? row.MinimumStock : 5,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };

                var created = await _productRepo.AddAsync(newProduct);
                byBarcode[barcode] = created;
                byNameAndPrice[namePriceKey] = created;
                batchCreatedByNameAndPrice[namePriceKey] = created;

                if (addedStock > 0 && _context != null)
                {
                    _context.Inventories.Add(new Inventory
                    {
                        ProductId = created.Id,
                        MovementType = StockMovementType.StockIn,
                        Quantity = addedStock,
                        StockBefore = 0,
                        StockAfter = addedStock,
                        Reference = "Excel Import",
                        Notes = $"Initial stock via Excel import (Sheet: {row.SheetPurchasePrice:0.##} + Transport: {request.TransportChargesPerUnit:0.##} = {finalPurchase:0.##}, Sale: {finalSale:0.##})",
                        UserId = request.UserId,
                        CreatedAt = DateTime.Now
                    });
                    await _context.SaveChangesAsync();
                }

                insertedCount++;
            }

            if (transaction != null)
                await transaction.CommitAsync();

            return new BulkImportProductResult(
                insertedCount,
                updatedCount,
                skippedCount,
                createdCategoriesCount,
                errors);
        }
        catch
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw;
        }
        finally
        {
            if (transaction != null)
                await transaction.DisposeAsync();
        }
    }

    private static string GenerateUniqueWwmBarcode(Dictionary<string, Product> existingByBarcode)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            string code = $"WWM-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
            if (!existingByBarcode.ContainsKey(code))
                return code;
        }
        return $"WWM-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
    }

    private static ProductDto ToDto(Product p) => ProductMapper.ToDto(p);
}
