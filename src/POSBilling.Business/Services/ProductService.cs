using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Business.Mappers;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;

namespace POSBilling.Business.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _productRepo;
    private readonly ICategoryRepository? _categoryRepo;
    private readonly IBrandRepository? _brandRepo;

    public ProductService(
        IProductRepository productRepo,
        ICategoryRepository? categoryRepo = null,
        IBrandRepository? brandRepo = null)
    {
        _productRepo = productRepo;
        _categoryRepo = categoryRepo;
        _brandRepo = brandRepo;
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

    private static ProductDto ToDto(Product p) => ProductMapper.ToDto(p);
}
