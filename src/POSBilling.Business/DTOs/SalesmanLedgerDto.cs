using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public record SalesmanLedgerEntryDto(
    int Id,
    int SalesmanId,
    string SalesmanName,
    DateTime EntryDate,
    SalesmanLedgerType EntryType,
    decimal Amount,
    string? Notes,
    int? ExpenseId,
    DateTime CreatedAt
);

public record CreateSalesmanLedgerEntryDto(
    int SalesmanId,
    DateTime EntryDate,
    SalesmanLedgerType EntryType,
    decimal Amount,
    string? Notes,
    bool RecordAsExpense = false,
    int? CreatedByUserId = null
);

public record SalesmanSaleCommissionDto(
    int SaleId,
    string InvoiceNumber,
    DateTime SaleDate,
    int UnitsSold,
    decimal SaleTotal,
    decimal SaleProfit,
    decimal CommissionEarned
);

public record SalesmanMonthlyStatementDto(
    int SalesmanId,
    string SalesmanName,
    string? Phone,
    int Year,
    int Month,
    decimal BaseSalary,
    decimal CommissionRate,
    CommissionBasis CommissionBasis,
    int TotalSalesCount,
    int TotalUnitsSold,
    decimal TotalSalesRevenue,
    decimal TotalSalesProfit,
    decimal CommissionEarned,
    decimal TotalAdvances,
    decimal TotalFines,
    decimal TotalBonuses,
    decimal TotalSalaryPaid,
    decimal NetPayable,
    List<SalesmanLedgerEntryDto> LedgerEntries,
    List<SalesmanSaleCommissionDto> SalesBreakdown
);
