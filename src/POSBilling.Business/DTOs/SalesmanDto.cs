namespace POSBilling.Business.DTOs;

public record SalesmanDto(
    int Id,
    string Name,
    string? Phone,
    string? Email,
    decimal CommissionRate,
    bool IsActive,
    int SalesCount
);

public record CreateSalesmanDto(
    string Name,
    string? Phone,
    string? Email,
    decimal CommissionRate
);
