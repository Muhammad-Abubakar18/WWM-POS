using System;

namespace POSBilling.Business.DTOs;

public record ProductVariantDto(
    int Id,
    int ProductId,
    string? Size,
    string? Color,
    string? Sku,
    int CurrentStock,
    int MinimumStock,
    decimal? AdditionalPrice,
    bool IsActive,
    DateTime CreatedAt,
    decimal? PurchasePrice = null
);

public record CreateProductVariantDto(
    int? Id,
    string? Size,
    string? Color,
    string? Sku,
    int CurrentStock,
    int MinimumStock = 2,
    decimal? AdditionalPrice = null,
    decimal? PurchasePrice = null
);
