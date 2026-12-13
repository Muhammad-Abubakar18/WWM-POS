using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public interface IProductRepository : IRepository<Product>
{
    Task<Product?> GetByBarcodeAsync(string barcode);
    Task<IEnumerable<Product>> GetByCategoryAsync(int categoryId);
    Task<IEnumerable<Product>> GetLowStockProductsAsync();
    Task<IEnumerable<Product>> SearchAsync(string searchTerm);
    Task<Product?> GetByIdIncludingInactiveAsync(int id);
    Task<IEnumerable<Product>> GetAllIncludingInactiveAsync();
    Task HardDeleteAsync(int id);
}
