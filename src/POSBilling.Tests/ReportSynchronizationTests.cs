using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Services;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Repositories;
using Xunit;
using Xunit.Abstractions;

namespace POSBilling.Tests;

public class ReportSynchronizationTests
{
    private readonly ITestOutputHelper _output;

    public ReportSynchronizationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Dashboard_GridReports_AndProfitTrends_Are100PercentSynchronized()
    {
        string clientDbPath = @"c:\Users\QS\Downloads\Client Projects\POS-Sport\TEST\extracted_db\POSBilling.db";
        if (!File.Exists(clientDbPath)) return;

        var options = new DbContextOptionsBuilder<POSBillingDbContext>()
            .UseSqlite($"Data Source={clientDbPath}")
            .Options;

        using var db = new POSBillingDbContext(options);
        try { await db.Database.ExecuteSqlRawAsync("ALTER TABLE Salesmen ADD COLUMN CommissionBasis INTEGER NOT NULL DEFAULT 0;"); } catch { }
        try { await db.Database.ExecuteSqlRawAsync("ALTER TABLE Salesmen ADD COLUMN MonthlySalary TEXT NOT NULL DEFAULT '0';"); } catch { }
        var saleRepo = new SaleRepository(db);
        var productRepo = new ProductRepository(db);
        var expenseRepo = new ExpenseRepository(db);
        var reportService = new ReportService(saleRepo, productRepo, expenseRepo, db);
        var pdfService = new ReportPdfService(db);

        var dates = new[]
        {
            new DateTime(2026, 11, 22),
            new DateTime(2026, 11, 21),
            new DateTime(2026, 11, 19),
            new DateTime(2026, 11, 18),
            new DateTime(2026, 11, 17)
        };

        foreach (var date in dates)
        {
            var summary = await reportService.GetDashboardSummaryAsync(date, date);
            var salesReports = (await reportService.GetDailySalesReportAsync(date, date)).ToList();
            var profitReports = (await reportService.GetDailyProfitReportAsync(date, date)).ToList();
            var trends = (await reportService.GetProfitTrendAsync(date, date, ReportGroupingType.Daily)).ToList();
            var pdfData = await pdfService.FetchReportDataAsync(date, date, "Audit");
            var repoTotalSales = await saleRepo.GetTotalSalesAsync(date.Date, date.Date.AddDays(1).AddTicks(-1));

            decimal gridSalesTotal = salesReports.Sum(s => s.TotalSales);
            decimal gridCashTotal = salesReports.Sum(s => s.CashSales);
            decimal gridCardTotal = salesReports.Sum(s => s.CardSales);
            decimal gridProfitTotal = profitReports.Sum(p => p.Profit);
            decimal trendProfitTotal = trends.Sum(t => t.Profit);

            _output.WriteLine($"Date: {date:yyyy-MM-dd}");
            _output.WriteLine($"  GrossSales  -> Dash: {summary.GrandTotal:N2} | Grid: {gridSalesTotal:N2} | PDF: {pdfData.Financials.GrossSales:N2} | Repo: {repoTotalSales:N2}");
            _output.WriteLine($"  GrossMargin -> Dash: {summary.RawProfit:N2} | Grid: {gridProfitTotal:N2} | Trend: {trendProfitTotal:N2} | PDF: {pdfData.Financials.RawProfit:N2}");
            _output.WriteLine($"  NetProfit   -> Dash: {summary.NetProfit:N2} | PDF: {pdfData.Financials.NetProfit:N2}");
            _output.WriteLine($"  Cash/Card   -> Dash: {summary.CashSales:N2}/{summary.CardSales:N2} | Grid: {gridCashTotal:N2}/{gridCardTotal:N2} | PDF: {pdfData.Financials.CashSales:N2}/{pdfData.Financials.CardSales:N2}");
            _output.WriteLine($"  Pending     -> Dash: {summary.TotalPendingAmount:N2} | PDF: {pdfData.Financials.PendingSalesAmount:N2}");

            // Assert exact 100% synchronization across every single reporting surface:
            Assert.Equal(gridSalesTotal, summary.GrandTotal);
            Assert.Equal(repoTotalSales, summary.GrandTotal);
            Assert.Equal(pdfData.Financials.GrossSales, summary.GrandTotal);

            Assert.Equal(gridProfitTotal, summary.RawProfit);
            Assert.Equal(trendProfitTotal, summary.RawProfit);
            Assert.Equal(pdfData.Financials.RawProfit, summary.RawProfit);
            Assert.Equal(pdfData.Financials.NetProfit, summary.NetProfit);

            Assert.Equal(gridCashTotal, summary.CashSales);
            Assert.Equal(gridCardTotal, summary.CardSales);
            Assert.Equal(pdfData.Financials.CashSales, summary.CashSales);
            Assert.Equal(pdfData.Financials.CardSales, summary.CardSales);
            Assert.Equal(pdfData.Financials.NetCashInDrawer, summary.NetCashInDrawer);
            Assert.Equal(pdfData.Financials.PendingSalesAmount, summary.TotalPendingAmount);
        }
    }
}
