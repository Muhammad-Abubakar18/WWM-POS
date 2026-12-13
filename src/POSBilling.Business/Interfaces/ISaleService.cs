using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface ISaleService
{
    Task<SaleDto> CreateSaleAsync(CreateSaleDto dto);
    Task<SaleDto?> GetByIdAsync(int id);
    Task<SaleDto?> GetByInvoiceNumberAsync(string invoiceNumber);
    Task<IEnumerable<SaleDto>> GetByDateRangeAsync(DateTime from, DateTime to);
    Task<IEnumerable<SaleDto>> GetPendingSalesAsync();
    Task<IEnumerable<PendingBillHistoryDto>> GetPendingSalesHistoryAsync();
    Task<bool> SettlePendingSaleAsync(int saleId, Common.Enums.PaymentMethod paymentMethod, decimal paidAmount);
    Task<bool> CancelSaleAsync(int saleId);
    Task<bool> ReturnSaleAsync(int saleId);
    Task<SaleDto> UpdateSaleAsync(UpdateSaleDto dto);
    Task<DashboardDto> GetDashboardDataAsync();
    Task DeleteSalesAsync(DateTime fromDate, DateTime toDate, bool restoreStock);
    Task<bool> DeleteSaleRecordAsync(int saleId);
    Task<bool> DeletePendingBillRecordAsync(int saleId);
    Task<bool> DismissPendingBillFromHistoryAsync(int saleId);
    Task<decimal> GetTodayPendingAmountReceivedAsync();
    Task<decimal> GetPendingAmountReceivedByDateRangeAsync(DateTime fromDate, DateTime toDate);
    Task<(int EligibleCount, int PreservedPendingCount, decimal EligibleRevenue)> GetCleanupPreviewAsync(DateTime cutoffDate);
    Task<(int DeletedCount, int PreservedPendingCount, string? BackupPath)> CleanupSalesHistoryAsync(DateTime cutoffDate, bool createBackup = true);
    Task<IEnumerable<OutsourceBillDto>> GetOutsourceBillsAsync(bool? pendingCostOnly = null);
    Task<bool> SettleOutsourceCostAsync(int saleId, int saleItemId, decimal unitCost, string? supplierName);
    Task<bool> SettleAllOutsourceCostsForSaleAsync(int saleId, IList<SettleOutsourceItemDto> items);
}
