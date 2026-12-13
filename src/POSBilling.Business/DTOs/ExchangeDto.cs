namespace POSBilling.Business.DTOs;

public record ExchangeDto(
    int Id,
    int OriginalSaleItemId,
    int OriginalProductId,
    string OriginalProductName,
    int NewProductId,
    string NewProductName,
    int? CustomerId,
    string? CustomerName,
    int Quantity,
    decimal OriginalUnitPrice,
    decimal NewUnitPrice,
    decimal PriceDifference,
    string? Notes,
    DateTime ExchangeDate
);

public record CreateExchangeDto(
    int OriginalSaleItemId,
    int OriginalProductId,
    int NewProductId,
    int? CustomerId,
    int? UserId,
    int Quantity,
    decimal OriginalUnitPrice,
    decimal NewUnitPrice,
    string? Notes
);

public record ReplacementItemDto(
    int ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice
);

public record CreateMultiExchangeDto(
    int OriginalSaleItemId,
    int OriginalProductId,
    int? CustomerId,
    int? UserId,
    int ReturnQuantity,
    decimal OriginalUnitPrice,
    List<ReplacementItemDto> ReplacementItems,
    string? Notes
);
