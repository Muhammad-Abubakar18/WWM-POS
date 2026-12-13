namespace POSBilling.Business.DTOs;

public record ProductDto(
    int Id,
    string Name,
    string? Barcode,
    string? Description,
    int CategoryId,
    string? CategoryName,
    int? BrandId,
    string? BrandName,
    string? Size,
    string? Color,
    string? Sport,
    string? Material,
    string? Gender,
    int? ParentProductId,
    int? WarrantyDays,
    decimal PurchasePrice,
    decimal SellingPrice,
    int CurrentStock,
    int MinimumStock,
    string? ImagePath,
    bool IsActive,
    List<ProductVariantDto>? Variants = null,
    string Unit = "Pcs"
);

public record CreateProductDto(
    string Name,
    string? Barcode,
    string? Description,
    int CategoryId,
    int? BrandId,
    string? Size,
    string? Color,
    string? Sport,
    string? Material,
    string? Gender,
    int? ParentProductId,
    int? WarrantyDays,
    decimal PurchasePrice,
    decimal SellingPrice,
    string? ImagePath,
    List<CreateProductVariantDto>? Variants = null,
    string Unit = "Pcs",
    int CurrentStock = 0,
    int MinimumStock = 5
);

