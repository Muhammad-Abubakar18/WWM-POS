using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface ISalesmanLedgerService
{
    Task<SalesmanMonthlyStatementDto> GetMonthlyStatementAsync(int salesmanId, int year, int month);
    Task<SalesmanLedgerEntryDto> AddEntryAsync(CreateSalesmanLedgerEntryDto dto);
    Task DeleteEntryAsync(int entryId);
    byte[] GenerateMonthlyStatementPdf(SalesmanMonthlyStatementDto statement, string storeName = "Walk & Wear Mall");
}
