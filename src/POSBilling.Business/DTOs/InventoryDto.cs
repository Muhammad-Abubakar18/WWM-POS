using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public record InventoryDto(
    int Id,
    int ProductId,
    string ProductName,
    StockMovementType MovementType,
    int Quantity,
    int StockBefore,
    int StockAfter,
    string? Notes,
    DateTime CreatedAt
);

public record SettingDto(string Key, string? Value, string? Description);
