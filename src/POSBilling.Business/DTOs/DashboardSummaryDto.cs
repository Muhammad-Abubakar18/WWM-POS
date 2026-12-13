using System;
using System.Collections.Generic;
using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public record OnlinePaymentBreakdownDto(
    decimal EasyPaisa,
    decimal JazzCash,
    decimal Bank,
    decimal Card,
    decimal Other
)
{
    public decimal Total => EasyPaisa + JazzCash + Bank + Card + Other;
}

public record ClearedPendingPaymentDetailDto(
    string InvoiceNumber,
    string CustomerName,
    DateTime OriginalSaleDate,
    DateTime PaidAt,
    decimal Amount,
    PaymentMethod PaymentMethod
);

public record DashboardSummaryDto(
    decimal GrandTotal,
    decimal TotalExpenses,
    decimal AdjustedExpenses,
    decimal PendingExpenses,
    decimal NetSales,
    decimal RawProfit,
    decimal NetProfit,
    decimal TotalTax,
    decimal TotalDiscount,
    decimal CashSales,
    decimal CardSales,
    decimal TotalPendingAmount = 0,
    OnlinePaymentBreakdownDto? OnlineBreakdown = null,
    decimal NetCashInDrawer = 0,
    decimal SplitSales = 0,
    decimal TotalAmountReceived = 0,
    decimal OldPendingRecoveredAmount = 0,
    decimal NewBillsPaidAmount = 0,
    IReadOnlyList<ClearedPendingPaymentDetailDto>? ClearedPendingDetails = null
);
