using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IInventoryService
{
    Task StockInAsync(int productId, int quantity, string? notes, int userId, int? variantId = null);
    Task StockOutAsync(int productId, int quantity, string? notes, int userId, int? variantId = null);
    Task AdjustStockAsync(int productId, int newStock, string? notes, int userId, int? variantId = null);
    Task<IEnumerable<InventoryDto>> GetHistoryAsync(int productId);
    Task<IEnumerable<ProductDto>> GetLowStockAsync();
    Task<bool> DeleteHistoryAsync(int inventoryId);
    Task<int> ClearHistoryAsync(int productId);
}
