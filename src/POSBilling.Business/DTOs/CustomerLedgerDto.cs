using System;
using System.Collections.Generic;
using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public enum LedgerEntryType
{
    Invoice,        // Debit: Increases customer's balance owed
    Payment,        // Credit: Decreases balance owed
    ReturnOrRefund, // Credit / Adj: Decreases balance owed
    Adjustment      // Debit or Credit
}

public record CustomerLedgerItemDetailDto(
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal TotalPrice,
    string? VariantDetails = null
);

public record CustomerLedgerEntryDto(
    DateTime Date,
    LedgerEntryType EntryType,
    string Reference,
    string Description,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance,
    int? SaleId = null,
    int? PaymentId = null,
    PaymentMethod? PaymentMethod = null,
    SaleStatus? SaleStatus = null,
    List<CustomerLedgerItemDetailDto>? Items = null
)
{
    public string FormattedDebit => Debit > 0 ? $"PKR {Debit:N0}" : "—";
    public string FormattedCredit => Credit > 0 ? $"PKR {Credit:N0}" : "—";
    public string FormattedRunningBalance => $"PKR {Math.Abs(RunningBalance):N0} {(RunningBalance > 0 ? "(Due)" : RunningBalance < 0 ? "(Adv)" : "(Nil)")}";
}

public record CustomerLedgerSummaryDto(
    decimal TotalDebit,
    decimal TotalCredit,
    decimal CurrentBalance,
    int TotalInvoicesCount,
    int TotalPaymentsCount,
    DateTime? FirstTransactionDate,
    DateTime? LastTransactionDate
)
{
    public string FormattedTotalDebit => $"PKR {TotalDebit:N0}";
    public string FormattedTotalCredit => $"PKR {TotalCredit:N0}";
    public string FormattedCurrentBalance => $"PKR {Math.Abs(CurrentBalance):N0} {(CurrentBalance > 0 ? "Due" : CurrentBalance < 0 ? "Advance" : "Cleared")}";
    public bool HasOutstanding => CurrentBalance > 0;
}

public record CustomerLedgerDto(
    int CustomerId,
    string CustomerName,
    string? CustomerPhone,
    string? CustomerEmail,
    string? CustomerAddress,
    DateTime? DateFrom,
    DateTime? DateTo,
    decimal OpeningBalance,
    CustomerLedgerSummaryDto Summary,
    List<CustomerLedgerEntryDto> Entries
);
