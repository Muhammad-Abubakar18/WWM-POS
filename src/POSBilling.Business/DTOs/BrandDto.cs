namespace POSBilling.Business.DTOs;

public record BrandDto(
    int Id,
    string Name,
    string? Country,
    string? Description,
    bool IsActive,
    int ProductCount
);

public record CreateBrandDto(
    string Name,
    string? Country,
    string? Description
);
