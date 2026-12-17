using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IProductService
{
    Task<IEnumerable<ProductDto>> GetAllAsync();
    Task<ProductDto?> GetByIdAsync(int id);
    Task<ProductDto?> GetByBarcodeAsync(string barcode);
    Task<IEnumerable<ProductDto>> SearchAsync(string searchTerm);
    Task<ProductDto> CreateAsync(CreateProductDto dto);
    Task UpdateAsync(int id, CreateProductDto dto);
    Task UpdateMinimumStockAsync(int id, int minStock);
    Task DeleteAsync(int id);
    Task HardDeleteAsync(int id);
    Task RestoreAsync(int id);
    Task<IEnumerable<ProductDto>> GetAllIncludingInactiveAsync();
    Task<BulkImportProductResult> BulkImportProductsAsync(BulkImportProductRequest request);
}
