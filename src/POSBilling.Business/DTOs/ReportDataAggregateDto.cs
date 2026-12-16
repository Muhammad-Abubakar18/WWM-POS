using System;
using System.Collections.Generic;

namespace POSBilling.Business.DTOs;

public class ReportExportOptions
{
    public bool IncludeFinancialSummary { get; set; } = true;
    public bool IncludeCharts { get; set; } = true;
    public bool IncludeSalesmenPerformance { get; set; } = true;
    public bool IncludeSalesHistory { get; set; } = true;
    public bool IncludeExpenses { get; set; } = true;
    public bool IncludeTopProducts { get; set; } = true;
    public bool IncludeLowStock { get; set; } = true;
}

public class BusinessReportInfoDto
{
    public string BusinessName { get; set; } = "Walk & Wear Mall";
    public string BusinessPhone { get; set; } = string.Empty;
    public string BusinessAddress { get; set; } = string.Empty;
    public string Currency { get; set; } = "PKR";
    public string LogoBase64 { get; set; } = string.Empty;
}

public class FinancialSummaryDto
{
    public int TotalInvoices { get; set; }
    public decimal GrossSales { get; set; }
    public decimal TotalDiscounts { get; set; }
    public decimal TotalTaxes { get; set; }
    public decimal NetSales { get; set; }
    public decimal TotalCostOfGoods { get; set; }
    public decimal RawProfit { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal PaidExpenses { get; set; }
    public decimal PendingExpenses { get; set; }
    public decimal NetProfit { get; set; }
    public decimal ProfitMargin { get; set; }
    public decimal CashSales { get; set; }
    public decimal CardSales { get; set; }
    public decimal BankSales { get; set; }
    public decimal PendingSalesAmount { get; set; }
    public decimal NetCashInDrawer { get; set; }
}

public class SalesmanPerformanceReportDto
{
    public int SalesmanId { get; set; }
    public string SalesmanName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public int InvoicesCount { get; set; }
    public int TotalUnitsSold { get; set; }
    public decimal TotalSalesAmount { get; set; }
    public decimal SharePercentage { get; set; }
    public POSBilling.Common.Enums.CommissionBasis CommissionBasis { get; set; } = POSBilling.Common.Enums.CommissionBasis.PercentOfSale;
    public decimal CommissionRate { get; set; }
    public decimal ProfitAmount { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal AverageBasketValue => InvoicesCount > 0 ? TotalSalesAmount / InvoicesCount : 0;
}

public class ReportInvoiceItemDto
{
    public DateTime Date { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = "Walk-in Customer";
    public string SalesmanName { get; set; } = "—";
    public int ItemsCount { get; set; }
    public int UnitsSold { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public string Status { get; set; } = "Completed";
}

public class ReportExpenseItemDto
{
    public DateTime Date { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CategoryName { get; set; } = "General";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Paid";
    public string? Notes { get; set; }
}

public class ReportTopProductDto
{
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
    public decimal Profit { get; set; }
}

public class ReportDailyTrendDto
{
    public DateTime Date { get; set; }
    public decimal Sales { get; set; }
    public decimal Cost { get; set; }
    public decimal Expenses { get; set; }
    public decimal NetProfit { get; set; }
}

public class ReportLowStockItemDto
{
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
    public int MinimumStock { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal TotalAssetValue => CurrentStock * PurchasePrice;
    public string Unit { get; set; } = "Pcs";
}

public class ReportDataAggregateDto
{
    public BusinessReportInfoDto BusinessInfo { get; set; } = new();
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.Now;
    public string GeneratedBy { get; set; } = "System Admin";
    public ReportExportOptions Options { get; set; } = new();

    public FinancialSummaryDto Financials { get; set; } = new();
    public List<SalesmanPerformanceReportDto> Salesmen { get; set; } = new();
    public List<ReportInvoiceItemDto> Invoices { get; set; } = new();
    public List<ReportExpenseItemDto> Expenses { get; set; } = new();
    public List<ReportTopProductDto> TopProducts { get; set; } = new();
    public List<ReportDailyTrendDto> DailyTrends { get; set; } = new();
    public List<ReportLowStockItemDto> LowStockItems { get; set; } = new();
}
