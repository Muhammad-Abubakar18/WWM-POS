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
    CommissionBasis CommissionBasis = CommissionBasis.PercentOfSale,
    decimal MonthlySalary = 0
);

public record CreateSalesmanDto(
    string Name,
    string? Phone,
    string? Email,
    decimal CommissionRate,
    CommissionBasis CommissionBasis = CommissionBasis.PercentOfSale,
    decimal MonthlySalary = 0
);
