using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface ISupplierService
{
    Task<IEnumerable<SupplierDto>> GetAllAsync();
    Task<IEnumerable<SupplierDto>> GetActiveSuppliersAsync();
    Task<SupplierDto?> GetByIdAsync(int id);
    Task<SupplierDto> CreateAsync(SupplierDto supplierDto);
    Task UpdateAsync(SupplierDto supplierDto);
    Task DeleteAsync(int id);
    Task ToggleStatusAsync(int id);
    Task<IEnumerable<SupplierDto>> GetPendingPaymentAlertsAsync();
    Task RecordClearHistoryAsync(SupplierHistoryDto historyDto);
    Task<IEnumerable<SupplierHistoryDto>> GetSupplierHistoryAsync();
    Task DeleteSupplierHistoryAsync(int historyId);
    Task<VendorLedgerDto?> GetVendorLedgerAsync(int supplierId, DateTime? fromDate = null, DateTime? toDate = null);
}
