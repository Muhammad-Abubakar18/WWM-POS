using System;
using System.Threading.Tasks;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IReportPdfService
{
    Task<ReportDataAggregateDto> FetchReportDataAsync(DateTime startDate, DateTime endDate, string generatedBy, ReportExportOptions? options = null);
    Task<byte[]> GenerateReportPdfBytesAsync(DateTime startDate, DateTime endDate, string generatedBy, ReportExportOptions? options = null);
    Task<byte[]> GenerateCustomerDetailedLedgerPdfBytesAsync(CustomerLedgerDto ledger, string businessName, string businessPhone, string businessAddress, string generatedBy);
    Task<byte[]> GenerateCustomerSummaryLedgerPdfBytesAsync(CustomerLedgerDto ledger, string businessName, string businessPhone, string businessAddress, string generatedBy);
    Task<byte[]> GenerateVendorDetailedLedgerPdfBytesAsync(VendorLedgerDto ledger, string businessName, string businessPhone, string businessAddress, string generatedBy);
    Task<byte[]> GenerateVendorSummaryLedgerPdfBytesAsync(VendorLedgerDto ledger, string businessName, string businessPhone, string businessAddress, string generatedBy);
}
