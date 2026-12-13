using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Repositories;

namespace POSBilling.Business.Services;

public class ReportService : IReportService
{
    private readonly ISaleRepository _saleRepository;
    private readonly IProductRepository _productRepository;
    private readonly IExpenseRepository _expenseRepository;
    private readonly POSBillingDbContext _context;

    public ReportService(
        ISaleRepository saleRepository,
        IProductRepository productRepository,
        IExpenseRepository expenseRepository,
        POSBillingDbContext context)
    {
        _saleRepository = saleRepository;
        _productRepository = productRepository;
        _expenseRepository = expenseRepository;
        _context = context;
    }

    public async Task<IEnumerable<SalesReportDto>> GetDailySalesReportAsync(DateTime startDate, DateTime endDate)
    {
        var start = startDate.Date;
        var end = endDate.Date.AddDays(1).AddTicks(-1);

        var periodSales = await _context.Sales
            .AsNoTracking()
            .Include(s => s.Payments)
            .Where(s => s.SaleDate >= start && s.SaleDate <= end &&
                        s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned)
            .ToListAsync();

        var payments = await _context.Payments
            .AsNoTracking()
            .Include(p => p.Sale)
            .Where(p => p.PaidAt >= start && p.PaidAt <= end &&
                        p.Sale != null &&
                        p.Sale.Status != SaleStatus.Cancelled &&
                        p.Sale.Status != SaleStatus.Returned)
            .ToListAsync();

        var allDates = periodSales.Select(s => s.SaleDate.Date)
            .Union(payments.Select(p => p.PaidAt.Date))
            .Distinct()
            .OrderBy(d => d);

        var dailyData = new List<SalesReportDto>();
        foreach (var date in allDates)
        {
            var daySales = periodSales.Where(s => s.SaleDate.Date == date).ToList();
            var dayPayments = payments.Where(p => p.PaidAt.Date == date).ToList();

            var directSales = daySales.Where(s => s.Payments == null || !s.Payments.Any()).ToList();

            decimal cashSales = directSales.Where(s => s.PaymentMethod == PaymentMethod.Cash).Sum(GetEffectiveDirectPaidAmount)
                              + dayPayments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);

            decimal cardSales = directSales.Where(s => s.PaymentMethod == PaymentMethod.Card).Sum(GetEffectiveDirectPaidAmount)
                              + dayPayments.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount);

            decimal totalNet = cashSales + cardSales;
            decimal totalDiscount = daySales.Sum(s => s.DiscountAmount);
            decimal totalTax = daySales.Sum(s => s.TaxAmount);
            decimal totalSales = daySales.Sum(s => s.TotalAmount);

            dailyData.Add(new SalesReportDto
            {
                Date = date,
                TotalInvoices = daySales.Count,
                TotalSales = totalSales,
                TotalDiscount = totalDiscount,
                TotalTax = totalTax,
                NetAmount = totalNet,
                CashSales = cashSales,
                CardSales = cardSales
            });
        }

        return dailyData;
    }

    public async Task<IEnumerable<ProfitReportDto>> GetDailyProfitReportAsync(DateTime startDate, DateTime endDate)
    {
        var start = startDate.Date;
        var end = endDate.Date.AddDays(1).AddTicks(-1);

        var validSales = await _context.Sales
            .AsNoTracking()
            .Include(s => s.SaleItems)
            .ThenInclude(si => si.Product)
            .Where(s => s.SaleDate >= start && s.SaleDate <= end &&
                        s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned)
            .ToListAsync();

        var dailyData = new List<ProfitReportDto>();

        foreach (var group in validSales.GroupBy(s => s.SaleDate.Date).OrderBy(g => g.Key))
        {
            decimal revenue = 0;
            decimal cost = 0;
            int itemsSold = 0;

            foreach (var sale in group)
            {
                revenue += (sale.SubTotal - sale.DiscountAmount - sale.ReturnAmount);
                if (sale.SaleItems != null)
                {
                    foreach (var item in sale.SaleItems)
                    {
                        itemsSold += item.Quantity;
                        decimal itemCost = 0;
                        if (item.TotalCost > 0)
                        {
                            itemCost = item.TotalCost;
                        }
                        else if (item.UnitCost > 0)
                        {
                            itemCost = item.Quantity * item.UnitCost;
                        }
                        else if (item.Product != null)
                        {
                            itemCost = POSBilling.Business.Helpers.CostCalculator.CalculateHistoricalItemCost(item, item.Product);
                        }
                        cost += itemCost;
                    }
                }
            }

            dailyData.Add(new ProfitReportDto
            {
                Date = group.Key,
                ItemsSold = itemsSold,
                Revenue = revenue,
                Cost = cost
            });
        }

        return dailyData;
    }

    public async Task<IEnumerable<InventoryReportDto>> GetInventoryReportAsync()
    {
        var products = await _productRepository.GetAllAsync();

        return products.Select(p => new InventoryReportDto
        {
            ProductId = p.Id,
            ProductName = p.Name,
            CategoryName = p.Category?.Name ?? "Uncategorized",
            CurrentStock = p.CurrentStock,
            MinimumStock = p.MinimumStock,
            PurchasePrice = p.PurchasePrice,
            SellingPrice = p.SellingPrice
        }).OrderBy(r => r.ProductName).ToList();
    }

    public async Task<IEnumerable<InventoryReportDto>> GetLowStockReportAsync()
    {
        var lowStock = await _productRepository.GetLowStockProductsAsync();

        return lowStock.Select(p => new InventoryReportDto
        {
            ProductId = p.Id,
            ProductName = p.Name,
            CategoryName = p.Category?.Name ?? "Uncategorized",
            CurrentStock = p.CurrentStock,
            MinimumStock = p.MinimumStock,
            PurchasePrice = p.PurchasePrice,
            SellingPrice = p.SellingPrice
        }).OrderBy(r => r.CurrentStock).ToList();
    }

    public async Task<decimal> GetTotalSalesForPeriodAsync(DateTime startDate, DateTime endDate)
    {
        var start = startDate.Date;
        var end = endDate.Date.AddDays(1).AddTicks(-1);
        var amounts = await _context.Sales
            .AsNoTracking()
            .Where(s => s.SaleDate >= start && s.SaleDate <= end &&
                        s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned)
            .Select(s => s.TotalAmount)
            .ToListAsync();
        return amounts.Sum();
    }

    public async Task<decimal> GetTotalProfitForPeriodAsync(DateTime startDate, DateTime endDate)
    {
        var profitReports = await GetDailyProfitReportAsync(startDate, endDate);
        return profitReports.Sum(p => p.Profit);
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(DateTime startDate, DateTime endDate)
    {
        var start = startDate.Date;
        var end = endDate.Date.AddDays(1).AddTicks(-1);

        // Period Sales: All valid (non-cancelled, non-returned) sales generated within the selected date range
        var periodSales = await _context.Sales
            .AsNoTracking()
            .Include(s => s.SaleItems)
            .ThenInclude(si => si.Product)
            .Include(s => s.Payments)
            .Where(s => s.SaleDate >= start && s.SaleDate <= end &&
                        s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned)
            .ToListAsync();

        decimal totalRevenue = 0;
        decimal totalTax = periodSales.Sum(s => s.TaxAmount);
        decimal totalDiscount = periodSales.Sum(s => s.DiscountAmount);
        decimal costOfGoods = 0;

        foreach (var sale in periodSales)
        {
            totalRevenue += sale.TotalAmount;
            if (sale.SaleItems != null)
            {
                foreach (var item in sale.SaleItems)
                {
                    decimal itemCost = 0;
                    if (item.TotalCost > 0)
                    {
                        itemCost = item.TotalCost;
                    }
                    else if (item.UnitCost > 0)
                    {
                        itemCost = item.Quantity * item.UnitCost;
                    }
                    else if (item.Product != null)
                    {
                        itemCost = POSBilling.Business.Helpers.CostCalculator.CalculateHistoricalItemCost(item, item.Product);
                    }
                    costOfGoods += itemCost;
                }
            }
        }

        decimal netProductRevenue = periodSales.Sum(s => s.SubTotal - s.DiscountAmount - s.ReturnAmount);
        decimal rawProfit = netProductRevenue - costOfGoods;
        decimal grandTotal = periodSales.Sum(s => s.TotalAmount);

        var expenses = (await _expenseRepository.GetByDateRangeAsync(start, end)).ToList();
        decimal adjustedExpenses = expenses.Where(e => e.IsAdjusted).Sum(e => e.Amount);
        decimal pendingExpenses = expenses.Where(e => !e.IsAdjusted).Sum(e => e.Amount);
        decimal totalExpenses = expenses.Sum(e => e.Amount);
        decimal netSales = grandTotal - adjustedExpenses;
        decimal netProfit = rawProfit - adjustedExpenses;

        var paymentsInPeriod = await _context.Payments
            .AsNoTracking()
            .Include(p => p.Sale)
            .ThenInclude(s => s!.Customer)
            .Where(p => p.PaidAt >= start && p.PaidAt <= end &&
                        p.Sale != null &&
                        p.Sale.Status != SaleStatus.Cancelled &&
                        p.Sale.Status != SaleStatus.Returned)
            .ToListAsync();

        var directSales = periodSales.Where(s => s.Payments == null || !s.Payments.Any()).ToList();
        decimal cashSales = directSales.Where(s => s.PaymentMethod == PaymentMethod.Cash).Sum(GetEffectiveDirectPaidAmount)
                          + paymentsInPeriod.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        decimal cardSales = directSales.Where(s => s.PaymentMethod == PaymentMethod.Card).Sum(GetEffectiveDirectPaidAmount)
                          + paymentsInPeriod.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount);
        decimal splitSales = directSales.Where(s => s.PaymentMethod == PaymentMethod.Split).Sum(GetEffectiveDirectPaidAmount)
                           + paymentsInPeriod.Where(p => p.Method == PaymentMethod.Split).Sum(p => p.Amount);
        decimal totalPendingAmount = periodSales.Sum(s => Math.Max(0, s.TotalAmount - s.PaidAmount));

        decimal totalAmountReceived = cashSales + cardSales + splitSales;
        var oldPendingPayments = paymentsInPeriod
            .Where(p => p.Sale!.SaleDate < start)
            .OrderBy(p => p.PaidAt)
            .ToList();
        decimal oldPendingRecoveredAmount = oldPendingPayments.Sum(p => p.Amount);
        decimal newBillsPaidAmount = Math.Max(0m, totalAmountReceived - oldPendingRecoveredAmount);

        var clearedPendingDetails = oldPendingPayments
            .Select(p => new ClearedPendingPaymentDetailDto(
                InvoiceNumber: p.Sale!.InvoiceNumber,
                CustomerName: string.IsNullOrWhiteSpace(p.Sale.Customer?.Name) ? "Walk-in Customer" : p.Sale.Customer.Name,
                OriginalSaleDate: p.Sale.SaleDate,
                PaidAt: p.PaidAt,
                Amount: p.Amount,
                PaymentMethod: p.Method
            ))
            .ToList();

        decimal easyPaisaSales = 0m;
        decimal jazzCashSales = 0m;
        decimal bankSales = 0m;
        decimal cardPosSales = 0m;
        decimal otherOnlineSales = 0m;

        foreach (var s in directSales.Where(s => s.PaymentMethod == PaymentMethod.Card))
        {
            decimal amt = GetEffectiveDirectPaidAmount(s);
            CategorizeOnline(s.Notes, amt, ref easyPaisaSales, ref jazzCashSales, ref bankSales, ref cardPosSales, ref otherOnlineSales);
        }
        foreach (var p in paymentsInPeriod.Where(p => p.Method == PaymentMethod.Card))
        {
            CategorizeOnline(p.Reference, p.Amount, ref easyPaisaSales, ref jazzCashSales, ref bankSales, ref cardPosSales, ref otherOnlineSales);
        }

        var onlineBreakdown = new OnlinePaymentBreakdownDto(
            easyPaisaSales,
            jazzCashSales,
            bankSales,
            cardPosSales,
            otherOnlineSales
        );

        decimal netCashInDrawer = cashSales - adjustedExpenses;

        return new DashboardSummaryDto(
            grandTotal,
            totalExpenses,
            adjustedExpenses,
            pendingExpenses,
            netSales,
            rawProfit,
            netProfit,
            totalTax,
            totalDiscount,
            cashSales,
            cardSales,
            totalPendingAmount,
            onlineBreakdown,
            netCashInDrawer,
            splitSales,
            totalAmountReceived,
            oldPendingRecoveredAmount,
            newBillsPaidAmount,
            clearedPendingDetails
        );
    }

    private static decimal GetEffectiveDirectPaidAmount(POSBilling.Data.Models.Sale s)
    {
        if (s.PaidAmount > 0)
            return Math.Min(s.PaidAmount, s.TotalAmount);
        return s.Status == SaleStatus.Completed ? s.TotalAmount : 0m;
    }

    private static void CategorizeOnline(string? notes, decimal amount, ref decimal easyPaisa, ref decimal jazzCash, ref decimal bank, ref decimal cardPos, ref decimal other)
    {
        string text = notes ?? "";
        if (text.Contains("EasyPaisa", StringComparison.OrdinalIgnoreCase))
            easyPaisa += amount;
        else if (text.Contains("JazzCash", StringComparison.OrdinalIgnoreCase))
            jazzCash += amount;
        else if (text.Contains("Bank", StringComparison.OrdinalIgnoreCase))
            bank += amount;
        else if (text.Contains("Card", StringComparison.OrdinalIgnoreCase) || text.Contains("POS", StringComparison.OrdinalIgnoreCase))
            cardPos += amount;
        else if (text.Contains("Other", StringComparison.OrdinalIgnoreCase))
            other += amount;
        else
            cardPos += amount;
    }

    public async Task<IEnumerable<ProductChartDto>> GetTopSellingProductsAsync(DateTime startDate, DateTime endDate, int count)
    {
        return await GetProductSalesRankingAsync(startDate, endDate, count, descending: true);
    }

    public async Task<IEnumerable<ProductChartDto>> GetLowSellingProductsAsync(DateTime startDate, DateTime endDate, int count)
    {
        return await GetProductSalesRankingAsync(startDate, endDate, count, descending: false);
    }

    private async Task<IEnumerable<ProductChartDto>> GetProductSalesRankingAsync(DateTime startDate, DateTime endDate, int count, bool descending)
    {
        var start = startDate.Date;
        var end = endDate.Date.AddDays(1).AddTicks(-1);

        var items = await _context.SaleItems
            .AsNoTracking()
            .Include(si => si.Product)
            .Include(si => si.Sale)
            .Where(si => si.Sale != null &&
                         si.Sale.SaleDate >= start &&
                         si.Sale.SaleDate <= end &&
                         si.Sale.Status != SaleStatus.Cancelled &&
                         si.Sale.Status != SaleStatus.Returned)
            .ToListAsync();

        var stats = items
            .GroupBy(si => si.Product?.Name ?? "Unknown Item")
            .Select(g => new ProductChartDto(
                g.Key,
                g.Sum(si => si.Quantity),
                g.Sum(si => si.TotalPrice)
            ));

        if (descending)
            return stats.OrderByDescending(x => x.TotalQuantitySold).Take(count).ToList();
        else
            return stats.OrderBy(x => x.TotalQuantitySold).Take(count).ToList();
    }

    public async Task<IEnumerable<ProfitTrendDto>> GetProfitTrendAsync(DateTime startDate, DateTime endDate, ReportGroupingType grouping)
    {
        var dailyProfit = await GetDailyProfitReportAsync(startDate, endDate);

        if (grouping == ReportGroupingType.Daily)
        {
            return dailyProfit.Select(d => new ProfitTrendDto(d.Date.ToString("MMM dd"), d.Profit)).ToList();
        }
        else if (grouping == ReportGroupingType.Weekly)
        {
            var cal = System.Globalization.DateTimeFormatInfo.CurrentInfo.Calendar;
            return dailyProfit
                .GroupBy(d => new { Year = d.Date.Year, Week = cal.GetWeekOfYear(d.Date, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Monday) })
                .Select(g => new ProfitTrendDto($"W{g.Key.Week} {g.Key.Year}", g.Sum(x => x.Profit)))
                .ToList();
        }
        else
        {
            return dailyProfit
                .GroupBy(d => new { d.Date.Year, d.Date.Month })
                .Select(g => new ProfitTrendDto(new DateTime(g.Key.Year, g.Key.Month, 1).ToString("MMM yyyy"), g.Sum(x => x.Profit)))
                .ToList();
        }
    }
}
