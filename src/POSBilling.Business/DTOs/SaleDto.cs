using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public record SaleItemDto(
    int Id,
    int? ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal TotalPrice,
    int? WarrantyDays,
    DateTime? WarrantyExpiresAt,
    int? ProductVariantId = null,
    string? SelectedSize = null,
    string? SelectedColor = null,
    string? CustomPrices = null,
    bool IsOutsourced = false,
    string? OutsourceItemName = null,
    string? OutsourceSupplier = null,
    bool IsCostSettled = false,
    decimal UnitCost = 0,
    decimal TotalCost = 0
);

public record VariantBreakdownDto(
    int ProductVariantId,
    int Quantity,
    decimal UnitPrice,
    string? Size = null,
    string? Color = null
);

public record CreateSaleItemDto(
    int? ProductId,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    int? ProductVariantId = null,
    string? SelectedSize = null,
    string? SelectedColor = null,
    IList<VariantBreakdownDto>? VariantBreakdown = null,
    bool IsOutsourced = false,
    string? OutsourceItemName = null,
    string? OutsourceSupplier = null,
    decimal UnitCost = 0,
    bool IsCostSettled = false
);

public record CreateSaleDto(
    int? CustomerId,
    string? CustomerName,
    string? CustomerPhone,
    int UserId,
    int? SalesmanId,
    IList<CreateSaleItemDto> Items,
    decimal DiscountAmount,
    decimal TaxPercent,
    decimal PaidAmount,
    PaymentMethod PaymentMethod,
    OrderType OrderType,
    string? Notes,
    bool HasReceipt,
    decimal ReturnAmount = 0,
    decimal PreviousPendingAmount = 0,
    decimal CashPaidAmount = 0,
    decimal OnlinePaidAmount = 0,
    string? OnlinePaymentChannel = null
);

public record UpdateSaleItemDto(
    int Id,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    string? CustomPrices = null,
    decimal UnitCost = 0,
    string? OutsourceSupplier = null,
    bool IsCostSettled = false,
    int? ProductId = null,
    int? ProductVariantId = null,
    string? ProductName = null,
    string? SelectedSize = null,
    string? SelectedColor = null,
    bool IsOutsourced = false,
    string? OutsourceItemName = null
);

public record UpdateSaleDto(
    int SaleId,
    string? CustomerName,
    string? CustomerPhone,
    int? SalesmanId,
    PaymentMethod PaymentMethod,
    OrderType OrderType,
    decimal DiscountAmount,
    decimal TaxPercent,
    decimal PaidAmount,
    IList<UpdateSaleItemDto> Items,
    string? Notes = null,
    decimal ReturnAmount = 0,
    decimal PreviousPendingAmount = 0
);

public record SaleDto(
    int Id,
    string InvoiceNumber,
    int? CustomerId,
    string? CustomerName,
    string? CustomerPhone,
    int? SalesmanId,
    string? SalesmanName,
    DateTime SaleDate,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal TaxPercent,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal ChangeAmount,
    PaymentMethod PaymentMethod,
    OrderType OrderType,
    SaleStatus Status,
    bool HasReceipt,
    IList<SaleItemDto> Items,
    string? Notes = null,
    bool IsOutsourced = false,
    bool HasPendingOutsourceCost = false,
    decimal ReturnAmount = 0,
    decimal PreviousPendingAmount = 0,
    IList<PaymentDto>? Payments = null
)
{
    public bool IsEdited => !string.IsNullOrEmpty(Notes) && Notes.Contains("[Edited");
    public decimal PendingAmount => Math.Max(0, TotalAmount - PaidAmount);
    public bool HasPendingBalance => PendingAmount > 0;
}

public record OutsourceBillDto(
    int SaleId,
    string InvoiceNumber,
    DateTime SaleDate,
    string? CustomerName,
    string? CustomerPhone,
    string? SalesmanName,
    decimal TotalBill,
    decimal TotalCost,
    decimal TotalProfit,
    decimal ProfitMarginPercent,
    bool HasPendingOutsourceCost,
    PaymentMethod PaymentMethod,
    SaleStatus Status,
    IList<OutsourceItemDto> OutsourceItems
)
{
    public string FormattedTotal => $"PKR {TotalBill:N0}";
    public string FormattedCost => $"PKR {TotalCost:N0}";
    public string FormattedProfit => TotalProfit >= 0 ? $"PKR {TotalProfit:N0}" : $"-PKR {Math.Abs(TotalProfit):N0}";
    public string FormattedMargin => $"{ProfitMarginPercent:F1}%";
    public string FormattedSaleDate => SaleDate.ToString("yyyy-MM-dd hh:mm tt");
    public string StatusBadge => HasPendingOutsourceCost ? "⏳ Pending Base Cost" : "✓ Profit Settled";
}

public record OutsourceItemDto(
    int SaleItemId,
    string ItemName,
    int Quantity,
    decimal UnitPrice,
    decimal TotalPrice,
    decimal UnitCost,
    decimal TotalCost,
    decimal Profit,
    decimal MarginPercent,
    string? SupplierName,
    bool IsCostSettled
);

public record SettleOutsourceItemDto(
    int SaleItemId,
    decimal UnitCost,
    string? SupplierName
);

public record TopSellingProductDto(
    int ProductId,
    string ProductName,
    int TotalQuantitySold,
    decimal TotalRevenue
);

public record SalesGraphDataDto(
    DateTime Date,
    decimal Amount
);

public record StockAlertDto(
    int ProductId,
    string ProductName,
    string? CategoryName,
    string VariantInfo,
    int CurrentStock,
    string AlertStatus,
    string AlertLevel,
    int MinimumStock = 2
);

public record DashboardDto(
    decimal TodaySales,
    decimal TodayExpense,
    decimal TodayNetSales,
    decimal MonthlySales,
    decimal MonthlyExpense,
    decimal MonthlyNetSales,
    int TotalProducts,
    int TotalCustomers,
    int TotalSuppliers,
    int LowStockCount,
    int PendingBillsCount,
    IList<SaleDto> RecentTransactions,
    IList<ProductDto> LowStockProducts,
    IList<TopSellingProductDto> TopSellingProducts,
    IList<SalesGraphDataDto> SalesGraphData,
    IList<SupplierDto> SupplierDueAlerts,
    IList<StockAlertDto>? StockAlerts = null,
    int LowVariantCount = 0,
    decimal TodayPendingReceived = 0
);

public record PaymentDto(
    int Id,
    int SaleId,
    PaymentMethod Method,
    decimal Amount,
    DateTime PaidAt,
    string? Reference
);

public record PendingBillHistoryDto(
    int SaleId,
    string InvoiceNumber,
    string? CustomerName,
    string? CustomerPhone,
    string? SalesmanName,
    DateTime SaleDate,
    decimal TotalBill,
    decimal PaidAmount,
    decimal PendingAmount,
    PaymentMethod PaymentMethod,
    SaleStatus Status,
    string? Notes,
    IList<PaymentDto> Payments
)
{
    public string FormattedTotal => $"PKR {TotalBill:N0}";
    public string FormattedPaid => $"PKR {PaidAmount:N0}";
    public string FormattedPending => PendingAmount > 0 ? $"PKR {PendingAmount:N0}" : "PKR 0 (Cleared)";
    public string FormattedSaleDate => SaleDate.ToString("yyyy-MM-dd hh:mm tt");
    public string StatusBadge => PendingAmount <= 0
        ? "✓ Fully Settled"
        : PaidAmount > 0
            ? "● Partially Paid"
            : "⏳ Unpaid Pending";
}
