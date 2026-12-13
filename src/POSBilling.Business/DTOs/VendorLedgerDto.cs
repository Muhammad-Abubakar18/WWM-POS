using System;
using System.Collections.Generic;

namespace POSBilling.Business.DTOs;

public enum VendorLedgerEntryType
{
    Bill,           // Debit: Purchase / Import consignment increases payable
    Payment,        // Credit: Cash/Bank payment to vendor decreases payable
    OutsourceBill,  // Debit: Outsourced/arranged item cost owed to vendor
    Adjustment      // Debit or Credit: Opening / manual balance reconciliation
}

public record VendorLedgerItemDetailDto(
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal TotalPrice,
    string? VariantDetails = null
);

public record VendorLedgerEntryDto(
    DateTime Date,
    VendorLedgerEntryType EntryType,
    string Reference,
    string Description,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance,
    string? HandledBy = null,
    List<VendorLedgerItemDetailDto>? Items = null
)
{
    public string FormattedDebit => Debit > 0 ? $"PKR {Debit:N0}" : "—";
    public string FormattedCredit => Credit > 0 ? $"PKR {Credit:N0}" : "—";
    public string FormattedRunningBalance =>
        $"PKR {Math.Abs(RunningBalance):N0} {(RunningBalance > 0 ? "(Payable)" : RunningBalance < 0 ? "(Adv)" : "(Nil)")}";
}

public record VendorLedgerSummaryDto(
    decimal TotalBills,
    decimal TotalPaid,
    decimal CurrentPayable,
    int TotalBillsCount,
    int TotalPaymentsCount,
    DateTime? FirstTransactionDate,
    DateTime? LastTransactionDate
)
{
    public string FormattedTotalBills => $"PKR {TotalBills:N0}";
    public string FormattedTotalPaid => $"PKR {TotalPaid:N0}";
    public string FormattedCurrentPayable =>
        $"PKR {Math.Abs(CurrentPayable):N0} {(CurrentPayable > 0 ? "Payable" : CurrentPayable < 0 ? "Advance" : "Cleared")}";
    public bool HasPayable => CurrentPayable > 0;
}

public record VendorLedgerDto(
    int SupplierId,
    string SupplierName,
    string? SupplierOf,
    string? Phone,
    string? Address,
    DateTime? DueDate,
    DateTime? DateFrom,
    DateTime? DateTo,
    decimal OpeningBalance,
    VendorLedgerSummaryDto Summary,
    List<VendorLedgerEntryDto> Entries
);
