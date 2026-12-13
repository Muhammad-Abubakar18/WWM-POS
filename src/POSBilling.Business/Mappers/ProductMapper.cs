using POSBilling.Business.DTOs;
using POSBilling.Data.Models;

namespace POSBilling.Business.Mappers;

/// <summary>Manual mapper helpers — replace with AutoMapper if needed in the future.</summary>
public static class ProductMapper
{
    public static ProductDto ToDto(Product p)
    {
        var activeVariants = p.ProductVariants?.Where(v => v.IsActive).ToList();
        int stock = (activeVariants != null && activeVariants.Count > 0)
            ? activeVariants.Sum(v => v.CurrentStock)
            : p.CurrentStock;

        return new(
            p.Id, p.Name, p.Barcode, p.Description,
            p.CategoryId, p.Category?.Name,
            p.BrandId, p.Brand?.Name,
            p.Size, p.Color, p.Sport, p.Material, p.Gender,
            p.ParentProductId, p.WarrantyDays,
            p.PurchasePrice, p.SellingPrice,
            stock, p.MinimumStock,
            p.ImagePath, p.IsActive,
            activeVariants?.Select(v => new ProductVariantDto(
                v.Id, v.ProductId, v.Size, v.Color, v.Sku, v.CurrentStock, v.MinimumStock, v.AdditionalPrice, v.IsActive, v.CreatedAt, v.PurchasePrice
            )).ToList(),
            p.Unit ?? "Pcs"
        );
    }

    public static Product ToEntity(CreateProductDto dto) => new()
    {
        Name = dto.Name,
        Barcode = dto.Barcode,
        Description = dto.Description,
        CategoryId = dto.CategoryId,
        BrandId = dto.BrandId,
        Size = dto.Size,
        Color = dto.Color,
        Sport = dto.Sport,
        Material = dto.Material,
        Gender = dto.Gender,
        ParentProductId = dto.ParentProductId,
        WarrantyDays = dto.WarrantyDays,
        PurchasePrice = dto.PurchasePrice,
        SellingPrice = dto.SellingPrice,
        Unit = dto.Unit ?? "Pcs",
        CurrentStock = 0,
        MinimumStock = 5,
        ImagePath = dto.ImagePath,
        IsActive = true,
        CreatedAt = DateTime.Now
    };

    public static void UpdateEntity(Product entity, CreateProductDto dto)
    {
        entity.Name = dto.Name;
        entity.Barcode = dto.Barcode;
        entity.Description = dto.Description;
        entity.CategoryId = dto.CategoryId;
        entity.BrandId = dto.BrandId;
        entity.Size = dto.Size;
        entity.Color = dto.Color;
        entity.Sport = dto.Sport;
        entity.Material = dto.Material;
        entity.Gender = dto.Gender;
        entity.ParentProductId = dto.ParentProductId;
        entity.WarrantyDays = dto.WarrantyDays;
        entity.PurchasePrice = dto.PurchasePrice;
        entity.SellingPrice = dto.SellingPrice;
        entity.Unit = dto.Unit ?? "Pcs";
        entity.ImagePath = dto.ImagePath;
        entity.UpdatedAt = DateTime.Now;
    }
}
