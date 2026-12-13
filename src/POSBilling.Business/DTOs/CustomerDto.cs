using System;
using System.Collections.Generic;

namespace POSBilling.Business.DTOs;

public record CustomerDto(
    int Id,
    string Name,
    string? Phone,
    string? Email,
    string? Address,
    int TotalOrders,
    decimal TotalPurchases,
    DateTime? LastOrderDate,
    bool IsActive,
    DateTime CreatedAt
)
{
    public string FormattedTotalPurchases => $"PKR {TotalPurchases:N0}";
    public string FormattedLastOrder => LastOrderDate.HasValue ? LastOrderDate.Value.ToString("yyyy-MM-dd") : "—";
    public bool HasPhone => !string.IsNullOrWhiteSpace(Phone);
}

public record CreateCustomerDto(
    string Name,
    string? Phone,
    string? Email,
    string? Address
);

public record UpdateCustomerDto(
    int Id,
    string Name,
    string? Phone,
    string? Email,
    string? Address,
    bool IsActive = true
);

public record CustomerReceivableSummaryDto(
    int CustomerId,
    string CustomerName,
    string? Phone,
    int PendingInvoicesCount,
    decimal TotalCreditGiven,
    decimal TotalPaid,
    decimal OutstandingDue,
    DateTime? LastSaleDate
);
