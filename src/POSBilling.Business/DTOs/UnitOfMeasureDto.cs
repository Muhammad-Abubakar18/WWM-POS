namespace POSBilling.Business.DTOs;

public record UnitOfMeasureDto(
    int Id,
    string Name,
    string? Symbol,
    string? Description,
    bool IsActive,
    int ProductCount = 0
);

public record CreateUnitOfMeasureDto(
    string Name,
    string? Symbol,
    string? Description
);
