using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public record SalesmanDto(
    int Id,
    string Name,
    string? Phone,
    string? Email,
    decimal CommissionRate,
    bool IsActive,
    int SalesCount,
    CommissionBasis CommissionBasis = CommissionBasis.PercentOfSale
);

public record CreateSalesmanDto(
    string Name,
    string? Phone,
    string? Email,
    decimal CommissionRate,
    CommissionBasis CommissionBasis = CommissionBasis.PercentOfSale
);
