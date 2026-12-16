using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Helpers;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace POSBilling.Business.Services;

public class ReportPdfService : IReportPdfService
{
    private readonly POSBillingDbContext _dbContext;
    private readonly IReportService? _reportService;

    static ReportPdfService()
    {
        // Community License for QuestPDF
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public ReportPdfService(POSBillingDbContext dbContext, IReportService? reportService = null)
    {
        _dbContext = dbContext;
        _reportService = reportService;
    }

    public async Task<ReportDataAggregateDto> FetchReportDataAsync(
        DateTime startDate,
        DateTime endDate,
        string generatedBy,
        ReportExportOptions? options = null)
    {
        options ??= new ReportExportOptions();
        var start = startDate.Date;
        var end = endDate.Date.AddDays(1).AddTicks(-1);

        var data = new ReportDataAggregateDto
        {
            StartDate = start,
            EndDate = endDate.Date,
            GeneratedAt = DateTime.Now,
            GeneratedBy = string.IsNullOrWhiteSpace(generatedBy) ? "System Administrator" : generatedBy,
            Options = options
        };

        // 1. Business Info from Settings
        var settingsList = await _dbContext.Settings.AsNoTracking().ToListAsync();
        var settings = settingsList.ToDictionary(s => s.Key, s => s.Value);

        data.BusinessInfo = new BusinessReportInfoDto
        {
            BusinessName = settings.GetValueOrDefault("BusinessName", "Walk & Wear Mall") ?? "Walk & Wear Mall",
            BusinessPhone = settings.GetValueOrDefault("BusinessPhone", "") ?? "",
            BusinessAddress = settings.GetValueOrDefault("BusinessAddress", "") ?? "",
            Currency = settings.GetValueOrDefault("Currency", "PKR") ?? "PKR",
            LogoBase64 = settings.GetValueOrDefault("BusinessLogo", "") ?? ""
        };

        // 2. Fetch Sales in Date Range
        var sales = await _dbContext.Sales
            .AsNoTracking()
            .Include(s => s.Customer)
            .Include(s => s.Salesman)
            .Include(s => s.Payments)
            .Include(s => s.SaleItems)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p!.Category)
            .Where(s => s.SaleDate >= start && s.SaleDate <= end)
            .OrderByDescending(s => s.SaleDate)
            .ToListAsync();

        var validSales = sales
            .Where(s => s.Status != SaleStatus.Cancelled && s.Status != SaleStatus.Returned)
            .ToList();

        var paymentsInPeriod = await _dbContext.Payments
            .AsNoTracking()
            .Include(p => p.Sale)
            .Where(p => p.PaidAt >= start && p.PaidAt <= end &&
                        p.Sale != null &&
                        p.Sale.Status != SaleStatus.Cancelled &&
                        p.Sale.Status != SaleStatus.Returned)
            .ToListAsync();

        // 3. Fetch Expenses in Date Range
        var expenses = await _dbContext.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDate >= start && e.ExpenseDate <= end)
            .OrderByDescending(e => e.ExpenseDate)
            .ToListAsync();

        // 4. Calculate Financial KPIs via Single Source of Truth (IReportService.GetDashboardSummaryAsync)
        var reportSvc = _reportService ?? new ReportService(
            new POSBilling.Data.Repositories.SaleRepository(_dbContext),
            new POSBilling.Data.Repositories.ProductRepository(_dbContext),
            new POSBilling.Data.Repositories.ExpenseRepository(_dbContext),
            _dbContext);

        var summary = await reportSvc.GetDashboardSummaryAsync(startDate, endDate);

        var grossSales = summary.GrandTotal;
        var totalDiscounts = summary.TotalDiscount;
        var totalTaxes = summary.TotalTax;
        var netSales = validSales.Sum(s => s.SubTotal - s.DiscountAmount - s.ReturnAmount);
        var totalCostOfGoods = netSales - summary.RawProfit;
        var rawProfit = summary.RawProfit;
        var totalExpenses = summary.TotalExpenses;
        var adjustedExpenses = summary.AdjustedExpenses;
        var directExpenses = summary.PendingExpenses;
        var netProfit = summary.NetProfit;
        var profitMargin = netSales > 0 ? (netProfit / netSales) * 100 : 0;

        data.Financials = new FinancialSummaryDto
        {
            TotalInvoices = validSales.Count,
            GrossSales = grossSales,
            TotalDiscounts = totalDiscounts,
            TotalTaxes = totalTaxes,
            NetSales = netSales,
            TotalCostOfGoods = totalCostOfGoods,
            RawProfit = rawProfit,
            TotalExpenses = totalExpenses,
            PaidExpenses = adjustedExpenses,
            PendingExpenses = directExpenses,
            NetProfit = netProfit,
            ProfitMargin = profitMargin,
            CashSales = summary.CashSales,
            CardSales = summary.CardSales,
            BankSales = summary.SplitSales,
            PendingSalesAmount = summary.TotalPendingAmount,
            NetCashInDrawer = summary.NetCashInDrawer
        };

        // 5. Salesmen Breakdown (Include registered salesmen & direct counter sales)
        var allSalesmen = await _dbContext.Salesmen.AsNoTracking().Where(sm => sm.IsActive).ToListAsync();

        foreach (var sm in allSalesmen)
        {
            var smSales = validSales.Where(s => s.SalesmanId == sm.Id).ToList();
            var smRevenue = smSales.Sum(s => s.TotalAmount);
            var commCalc = POSBilling.Business.Helpers.CommissionCalculator.Calculate(smSales, sm.CommissionRate, sm.CommissionBasis);
            var share = grossSales > 0 ? (smRevenue / grossSales) * 100 : 0;

            data.Salesmen.Add(new SalesmanPerformanceReportDto
            {
                SalesmanId = sm.Id,
                SalesmanName = sm.Name,
                PhoneNumber = sm.Phone ?? "",
                InvoicesCount = smSales.Count,
                TotalUnitsSold = commCalc.UnitsSold,
                TotalSalesAmount = smRevenue,
                SharePercentage = share,
                CommissionBasis = sm.CommissionBasis,
                CommissionRate = sm.CommissionRate,
                ProfitAmount = commCalc.Profit,
                CommissionAmount = commCalc.CommissionAmount
            });
        }

        // Check for sales without assigned salesman (Direct Store / Counter)
        var unassignedSales = validSales.Where(s => !s.SalesmanId.HasValue || !allSalesmen.Any(sm => sm.Id == s.SalesmanId.Value)).ToList();
        if (unassignedSales.Count > 0)
        {
            var unassignedRev = unassignedSales.Sum(s => s.TotalAmount);
            var unassignedUnits = unassignedSales.Sum(s => s.SaleItems.Sum(i => i.Quantity));
            var share = grossSales > 0 ? (unassignedRev / grossSales) * 100 : 0;

            data.Salesmen.Add(new SalesmanPerformanceReportDto
            {
                SalesmanId = 0,
                SalesmanName = "Direct Counter / Store Sales",
                PhoneNumber = "—",
                InvoicesCount = unassignedSales.Count,
                TotalUnitsSold = unassignedUnits,
                TotalSalesAmount = unassignedRev,
                SharePercentage = share
            });
        }

        data.Salesmen = data.Salesmen.OrderByDescending(sm => sm.TotalSalesAmount).ToList();

        // 6. Sales Invoices
        data.Invoices = sales.Take(100).Select(s => new ReportInvoiceItemDto
        {
            Date = s.SaleDate,
            InvoiceNumber = s.InvoiceNumber,
            CustomerName = s.Customer?.Name ?? "Walk-in Customer",
            SalesmanName = s.Salesman?.Name ?? "—",
            ItemsCount = s.SaleItems.Count,
            UnitsSold = s.SaleItems.Sum(i => i.Quantity),
            SubTotal = s.SubTotal,
            Discount = s.DiscountAmount,
            TotalAmount = s.TotalAmount,
            PaymentMethod = s.PaymentMethod.ToString(),
            Status = s.Status.ToString()
        }).ToList();

        // 7. Expenses
        data.Expenses = expenses.Take(100).Select(e => new ReportExpenseItemDto
        {
            Date = e.ExpenseDate,
            Title = e.Description,
            CategoryName = string.IsNullOrWhiteSpace(e.Category) ? "General" : e.Category,
            Amount = e.Amount,
            Status = e.IsAdjusted ? "Adjusted" : "Direct",
            Notes = e.Notes
        }).ToList();

        // 8. Top Selling Products
        var itemGroups = validSales
            .SelectMany(s => s.SaleItems)
            .GroupBy(i => i.ProductId)
            .Select(g =>
            {
                var first = g.First();
                var pName = first.Product?.Name ?? (first.IsOutsourced ? (first.OutsourceItemName ?? "Arranged Item") : $"Product #{g.Key}");
                var pUnits = g.Sum(x => x.Quantity);
                var pRev = g.Sum(x => x.TotalPrice);
                var pCost = g.Sum(x => x.TotalCost > 0 ? x.TotalCost : (x.UnitCost > 0 ? x.Quantity * x.UnitCost : (x.Product != null ? POSBilling.Business.Helpers.CostCalculator.CalculateHistoricalItemCost(x, x.Product) : 0m)));
                return new ReportTopProductDto
                {
                    ProductName = pName,
                    CategoryName = first.Product?.Category?.Name ?? (first.IsOutsourced ? "Outsourced" : ""),
                    UnitsSold = pUnits,
                    Revenue = pRev,
                    Profit = pRev - pCost
                };
            })
            .OrderByDescending(x => x.Revenue)
            .Take(10)
            .ToList();
        data.TopProducts = itemGroups;

        // 9. Daily Trends
        var daysSpan = (endDate.Date - startDate.Date).Days + 1;
        var trendDict = new Dictionary<DateTime, ReportDailyTrendDto>();
        for (int i = 0; i < Math.Min(31, daysSpan); i++)
        {
            var d = startDate.Date.AddDays(i);
            trendDict[d] = new ReportDailyTrendDto { Date = d };
        }

        foreach (var s in validSales)
        {
            var d = s.SaleDate.Date;
            if (trendDict.TryGetValue(d, out var tr))
            {
                tr.Sales += (s.SubTotal - s.DiscountAmount - s.ReturnAmount);
                decimal sCost = 0;
                if (s.SaleItems != null)
                {
                    foreach (var x in s.SaleItems)
                    {
                        sCost += x.TotalCost > 0 ? x.TotalCost : (x.UnitCost > 0 ? x.Quantity * x.UnitCost : (x.Product != null ? POSBilling.Business.Helpers.CostCalculator.CalculateHistoricalItemCost(x, x.Product) : 0m));
                    }
                }
                tr.Cost += sCost;
            }
        }

        foreach (var e in expenses.Where(e => e.IsAdjusted))
        {
            var d = e.ExpenseDate.Date;
            if (trendDict.TryGetValue(d, out var tr))
            {
                tr.Expenses += e.Amount;
            }
        }

        foreach (var tr in trendDict.Values)
        {
            tr.NetProfit = (tr.Sales - tr.Cost) - tr.Expenses;
        }
        data.DailyTrends = trendDict.Values.OrderBy(x => x.Date).ToList();

        // 10. Low Stock Alerts
        var lowStock = await _dbContext.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.IsActive && p.CurrentStock <= p.MinimumStock)
            .OrderBy(p => p.CurrentStock)
            .Take(25)
            .ToListAsync();

        data.LowStockItems = lowStock.Select(p => new ReportLowStockItemDto
        {
            ProductName = p.Name,
            CategoryName = p.Category?.Name ?? "General",
            CurrentStock = p.CurrentStock,
            MinimumStock = p.MinimumStock,
            PurchasePrice = p.PurchasePrice,
            Unit = p.Unit ?? "Pcs"
        }).ToList();

        return data;
    }

    public async Task<byte[]> GenerateReportPdfBytesAsync(
        DateTime startDate,
        DateTime endDate,
        string generatedBy,
        ReportExportOptions? options = null)
    {
        var data = await FetchReportDataAsync(startDate, endDate, generatedBy, options);

        // Pre-render charts into high-res PNG bytes
        byte[]? trendChartBytes = null;
        byte[]? salesmenChartBytes = null;
        byte[]? topProductsChartBytes = null;

        if (data.Options.IncludeCharts)
        {
            try { trendChartBytes = ReportChartRenderer.RenderTrendChart(data.DailyTrends); } catch { }
            try { salesmenChartBytes = ReportChartRenderer.RenderSalesmenChart(data.Salesmen); } catch { }
            try { topProductsChartBytes = ReportChartRenderer.RenderTopProductsChart(data.TopProducts); } catch { }
        }

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(26);
                page.DefaultTextStyle(x => x.FontFamily("Segoe UI").FontSize(9.5f).FontColor("#1E293B"));

                // ── HEADER ─────────────────────────────────────────────────────────────
                page.Header().Element(headerContainer =>
                {
                    headerContainer.Column(col =>
                    {
                        col.Item().Row(row =>
                        {
                            RenderHeaderLogo(row, ResolveReportLogoBytes(data.BusinessInfo.LogoBase64));

                            row.RelativeItem().Column(titleCol =>
                            {
                                titleCol.Item().Text(data.BusinessInfo.BusinessName)
                                    .FontSize(18).Bold().FontColor("#0F172A");

                                if (!string.IsNullOrWhiteSpace(data.BusinessInfo.BusinessAddress))
                                {
                                    titleCol.Item().Text(data.BusinessInfo.BusinessAddress)
                                        .FontSize(8.5f).FontColor("#64748B");
                                }
                                if (!string.IsNullOrWhiteSpace(data.BusinessInfo.BusinessPhone))
                                {
                                    titleCol.Item().Text($"Phone: {data.BusinessInfo.BusinessPhone}")
                                        .FontSize(8.5f).FontColor("#64748B");
                                }
                            });

                            row.ConstantItem(260).AlignRight().Column(metaCol =>
                            {
                                metaCol.Item().Background("#0284C7").Padding(6).PaddingHorizontal(10).AlignRight()
                                    .Text("BUSINESS PERFORMANCE REPORT")
                                    .FontSize(11).Bold().FontColor("#FFFFFF");

                                metaCol.Item().PaddingTop(4).Text($"Period: {data.StartDate:dd MMM yyyy} – {data.EndDate:dd MMM yyyy}")
                                    .FontSize(9).Bold().FontColor("#0F172A");

                                metaCol.Item().Text($"Generated: {data.GeneratedAt:dd MMM yyyy hh:mm tt}")
                                    .FontSize(8).FontColor("#64748B");

                                metaCol.Item().Text($"Prepared By: {data.GeneratedBy}")
                                    .FontSize(8).FontColor("#64748B");
                            });
                        });

                        col.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor("#E2E8F0");
                    });
                });

                // ── CONTENT ────────────────────────────────────────────────────────────
                page.Content().PaddingVertical(10).Column(col =>
                {
                    // 1. FINANCIAL SUMMARY METRIC CARDS
                    if (data.Options.IncludeFinancialSummary)
                    {
                        col.Item().Text("📊 EXECUTIVE FINANCIAL SUMMARY").FontSize(11).Bold().FontColor("#0F172A");
                        col.Item().PaddingTop(6).Row(r1 =>
                        {
                            r1.RelativeItem().Element(c => RenderKpiCard(c, "💰 Gross Sales Revenue", $"{data.Financials.GrossSales:N0} PKR", $"{data.Financials.TotalInvoices} Completed Orders", "#0284C7", "#F0F9FF"));
                            r1.Spacing(8);
                            r1.RelativeItem().Element(c => RenderKpiCard(c, "🏷️ Net Sales (After Disc/Tax)", $"{data.Financials.NetSales:N0} PKR", $"Disc: {data.Financials.TotalDiscounts:N0} • Tax: {data.Financials.TotalTaxes:N0}", "#475569", "#F8FAFC"));
                            r1.Spacing(8);
                            r1.RelativeItem().Element(c => RenderKpiCard(c, "📉 Total Expenses", $"{data.Financials.TotalExpenses:N0} PKR", $"Direct: {data.Financials.PendingExpenses:N0} • Adjusted: {data.Financials.PaidExpenses:N0}", "#DC2626", "#FEF2F2"));
                        });

                        col.Item().PaddingTop(8).Row(r2 =>
                        {
                            var profitBg = data.Financials.NetProfit >= 0 ? "#ECFDF5" : "#FEF2F2";
                            var profitColor = data.Financials.NetProfit >= 0 ? "#059669" : "#DC2626";

                            r2.RelativeItem().Element(c => RenderKpiCard(c, "📈 Net Profit (Bottom Line)", $"{data.Financials.NetProfit:N0} PKR", $"Margin: {data.Financials.ProfitMargin:F1}% (Raw: {data.Financials.RawProfit:N0})", profitColor, profitBg));
                            r2.Spacing(8);
                            r2.RelativeItem().Element(c => RenderKpiCard(c, "💳 Payment Distribution", $"Cash (Net): {data.Financials.NetCashInDrawer:N0}", $"Gross Cash: {data.Financials.CashSales:N0} • Card: {data.Financials.CardSales:N0}", "#8B5CF6", "#F5F3FF"));
                            r2.Spacing(8);
                            r2.RelativeItem().Element(c => RenderKpiCard(c, "⏳ Pending Receivables", $"{data.Financials.PendingSalesAmount:N0} PKR", "Unsettled / Pending Orders", "#EA580C", "#FFF7ED"));
                        });

                        col.Item().PaddingVertical(10).LineHorizontal(0.8f).LineColor("#E2E8F0");
                    }

                    // 2. VISUAL CHARTS
                    if (data.Options.IncludeCharts)
                    {
                        if (trendChartBytes != null && trendChartBytes.Length > 0)
                        {
                            col.Item().PaddingBottom(10).Element(c =>
                            {
                                c.Border(1).BorderColor("#E2E8F0").Padding(4).Image(trendChartBytes);
                            });
                        }

                        if (salesmenChartBytes != null && salesmenChartBytes.Length > 0 && data.Salesmen.Count > 0)
                        {
                            col.Item().PaddingBottom(10).Element(c =>
                            {
                                c.Border(1).BorderColor("#E2E8F0").Padding(4).Image(salesmenChartBytes);
                            });
                        }

                        if (topProductsChartBytes != null && topProductsChartBytes.Length > 0 && data.TopProducts.Count > 0)
                        {
                            col.Item().PaddingBottom(10).Element(c =>
                            {
                                c.Border(1).BorderColor("#E2E8F0").Padding(4).Image(topProductsChartBytes);
                            });
                        }

                        col.Item().PaddingBottom(8).LineHorizontal(0.8f).LineColor("#E2E8F0");
                    }

                    // 3. SALESMEN PERFORMANCE TABLE
                    if (data.Options.IncludeSalesmenPerformance && data.Salesmen.Count > 0)
                    {
                        col.Item().PaddingBottom(4).Text("👥 SALESMEN & STAFF PERFORMANCE BREAKDOWN").FontSize(11).Bold().FontColor("#0F172A");
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(3.2f);
                                columns.RelativeColumn(1.4f);
                                columns.RelativeColumn(1.4f);
                                columns.RelativeColumn(2.2f);
                                columns.RelativeColumn(1.4f);
                                columns.RelativeColumn(1.9f);
                                columns.RelativeColumn(2.2f);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(StyleTableHeader).Text("Salesman / Staff Member");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Invoices");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Units");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Revenue (PKR)");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("% Share");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Avg Ticket");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Commission");
                            });

                            foreach (var sm in data.Salesmen)
                            {
                                string rateHint = sm.SalesmanId > 0
                                    ? $"  ({POSBilling.Business.Helpers.CommissionCalculator.FormatRateDisplay(sm.CommissionRate, sm.CommissionBasis)})"
                                    : string.Empty;

                                table.Cell().Element(StyleTableCell).Text($"{sm.SalesmanName}{rateHint}").Bold();
                                table.Cell().Element(StyleTableCell).AlignRight().Text(sm.InvoicesCount.ToString("N0"));
                                table.Cell().Element(StyleTableCell).AlignRight().Text(sm.TotalUnitsSold.ToString("N0"));
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{sm.TotalSalesAmount:N0} PKR").Bold().FontColor("#0284C7");
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{sm.SharePercentage:F1}%");
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{sm.AverageBasketValue:N0} PKR");
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{sm.CommissionAmount:N0} PKR").Bold().FontColor("#7C3AED");
                            }

                            // Summary Total Row
                            var totalInvoices = data.Salesmen.Sum(s => s.InvoicesCount);
                            var totalUnits = data.Salesmen.Sum(s => s.TotalUnitsSold);
                            var totalSales = data.Salesmen.Sum(s => s.TotalSalesAmount);
                            var totalCommission = data.Salesmen.Sum(s => s.CommissionAmount);
                            var avgTicket = totalInvoices > 0 ? totalSales / totalInvoices : 0;

                            table.Cell().Element(StyleTableTotalCell).Text("TOTAL STORE SALES").Bold();
                            table.Cell().Element(StyleTableTotalCell).AlignRight().Text(totalInvoices.ToString("N0")).Bold();
                            table.Cell().Element(StyleTableTotalCell).AlignRight().Text(totalUnits.ToString("N0")).Bold();
                            table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"{totalSales:N0} PKR").Bold().FontColor("#059669");
                            table.Cell().Element(StyleTableTotalCell).AlignRight().Text("100.0%").Bold();
                            table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"{avgTicket:N0} PKR").Bold();
                            table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"{totalCommission:N0} PKR").Bold().FontColor("#7C3AED");
                        });

                        col.Item().PaddingVertical(10).LineHorizontal(0.8f).LineColor("#E2E8F0");
                    }

                    // 4. RECENT SALES INVOICES (Up to top records)
                    if (data.Options.IncludeSalesHistory && data.Invoices.Count > 0)
                    {
                        col.Item().PaddingBottom(4).Row(r =>
                        {
                            r.RelativeItem().Text($"📑 SALES INVOICES HISTORY ({data.Invoices.Count} records)").FontSize(11).Bold().FontColor("#0F172A");
                        });

                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2.2f);
                                columns.RelativeColumn(2.2f);
                                columns.RelativeColumn(2.5f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.8f);
                                columns.RelativeColumn(2f);
                                columns.RelativeColumn(1.5f);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(StyleTableHeader).Text("Date & Time");
                                header.Cell().Element(StyleTableHeader).Text("Invoice #");
                                header.Cell().Element(StyleTableHeader).Text("Customer");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Units");
                                header.Cell().Element(StyleTableHeader).Text("Payment");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Total (PKR)");
                                header.Cell().Element(StyleTableHeader).Text("Status");
                            });

                            foreach (var inv in data.Invoices.Take(40))
                            {
                                table.Cell().Element(StyleTableCell).Text(inv.Date.ToString("dd/MM/yy HH:mm")).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(inv.InvoiceNumber).Bold().FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(inv.CustomerName).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).AlignRight().Text(inv.UnitsSold.ToString()).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(inv.PaymentMethod).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{inv.TotalAmount:N0}").Bold().FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(inv.Status).FontSize(8.5f);
                            }
                        });

                        col.Item().PaddingVertical(10).LineHorizontal(0.8f).LineColor("#E2E8F0");
                    }

                    // 5. EXPENSES BREAKDOWN TABLE
                    if (data.Options.IncludeExpenses && data.Expenses.Count > 0)
                    {
                        col.Item().PaddingBottom(4).Text($"📉 EXPENSE BREAKDOWN ({data.Expenses.Count} entries)").FontSize(11).Bold().FontColor("#0F172A");
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2f);
                                columns.RelativeColumn(2.5f);
                                columns.RelativeColumn(4f);
                                columns.RelativeColumn(2f);
                                columns.RelativeColumn(1.8f);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(StyleTableHeader).Text("Date");
                                header.Cell().Element(StyleTableHeader).Text("Category");
                                header.Cell().Element(StyleTableHeader).Text("Description");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Amount (PKR)");
                                header.Cell().Element(StyleTableHeader).Text("Status");
                            });

                            foreach (var exp in data.Expenses.Take(30))
                            {
                                table.Cell().Element(StyleTableCell).Text(exp.Date.ToString("dd/MM/yyyy")).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(exp.CategoryName).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(exp.Title).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{exp.Amount:N0} PKR").Bold().FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(exp.Status).FontSize(8.5f);
                            }
                        });

                        col.Item().PaddingVertical(10).LineHorizontal(0.8f).LineColor("#E2E8F0");
                    }

                    // 6. LOW STOCK ALERTS
                    if (data.Options.IncludeLowStock && data.LowStockItems.Count > 0)
                    {
                        col.Item().PaddingBottom(4).Text($"⚠️ LOW STOCK & INVENTORY ALERTS ({data.LowStockItems.Count} items)").FontSize(11).Bold().FontColor("#DC2626");
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(4f);
                                columns.RelativeColumn(2.5f);
                                columns.RelativeColumn(2f);
                                columns.RelativeColumn(2f);
                                columns.RelativeColumn(2.5f);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(StyleTableHeader).Text("Product Name");
                                header.Cell().Element(StyleTableHeader).Text("Category");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Current Stock");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Min Stock");
                                header.Cell().Element(StyleTableHeader).AlignRight().Text("Total Asset Value");
                            });

                            foreach (var ls in data.LowStockItems.Take(25))
                            {
                                table.Cell().Element(StyleTableCell).Text(ls.ProductName).Bold().FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).Text(ls.CategoryName).FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{ls.CurrentStock} {ls.Unit}").Bold().FontColor("#DC2626").FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{ls.MinimumStock} {ls.Unit}").FontSize(8.5f);
                                table.Cell().Element(StyleTableCell).AlignRight().Text($"{ls.TotalAssetValue:N0} PKR").FontSize(8.5f);
                            }
                        });
                    }
                });

                // ── FOOTER ─────────────────────────────────────────────────────────────
                page.Footer().Element(footerContainer =>
                {
                    footerContainer.Column(fCol =>
                    {
                        fCol.Item().LineHorizontal(1).LineColor("#E2E8F0");
                        fCol.Item().PaddingTop(4).Row(row =>
                        {
                            row.RelativeItem().Text("CONFIDENTIAL • System Generated Executive Business Report • Walk & Wear Mall")
                                .FontSize(7.5f).FontColor("#94A3B8");

                            row.RelativeItem().AlignRight().Text(text =>
                            {
                                text.Span("Page ").FontSize(8).FontColor("#94A3B8");
                                text.CurrentPageNumber().FontSize(8).FontColor("#0F172A").Bold();
                                text.Span(" of ").FontSize(8).FontColor("#94A3B8");
                                text.TotalPages().FontSize(8).FontColor("#0F172A").Bold();
                            });
                        });
                    });
                });
            });
        });

        using var memoryStream = new MemoryStream();
        document.GeneratePdf(memoryStream);
        return memoryStream.ToArray();
    }

    public Task<byte[]> GenerateCustomerDetailedLedgerPdfBytesAsync(
        CustomerLedgerDto ledger,
        string businessName,
        string businessPhone,
        string businessAddress,
        string generatedBy)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#1E293B"));

                // Header
                page.Header().Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        RenderHeaderLogo(row, ResolveReportLogoBytes(null));

                        row.RelativeItem(3).Column(col =>
                        {
                            col.Item().Text(string.IsNullOrWhiteSpace(businessName) ? "Walk & Wear Mall" : businessName.ToUpper())
                                .FontSize(16).Bold().FontColor("#0F172A");

                            var bInfo = new List<string>();
                            if (!string.IsNullOrWhiteSpace(businessPhone)) bInfo.Add($"📞 {businessPhone}");
                            if (!string.IsNullOrWhiteSpace(businessAddress)) bInfo.Add($"📍 {businessAddress}");
                            if (bInfo.Any())
                            {
                                col.Item().PaddingTop(2).Text(string.Join("   •   ", bInfo))
                                    .FontSize(8).FontColor("#64748B");
                            }

                            col.Item().PaddingTop(4).Text("CUSTOMER STATEMENT OF ACCOUNT (DETAILED LEDGER)")
                                .FontSize(11).Bold().FontColor("#4F46E5");
                        });

                        row.RelativeItem(2).AlignRight().Column(col =>
                        {
                            col.Item().Text($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#64748B");
                            col.Item().Text($"Printed By: {generatedBy}").FontSize(8).FontColor("#64748B");

                            string periodText = (ledger.DateFrom.HasValue || ledger.DateTo.HasValue)
                                ? $"Period: {(ledger.DateFrom?.ToString("yyyy-MM-dd") ?? "Beginning")} to {(ledger.DateTo?.ToString("yyyy-MM-dd") ?? "Present")}"
                                : "Period: All Time Statement";
                            col.Item().PaddingTop(2).Text(periodText).FontSize(8).Bold().FontColor("#0F172A");
                        });
                    });

                    // Customer Info Card & KPI Cards
                    header.Item().PaddingTop(8).Row(row =>
                    {
                        // Customer Profile
                        row.RelativeItem(2).Background("#F8FAFC").Border(1).BorderColor("#CBD5E1").Padding(8).Column(c =>
                        {
                            c.Item().Text($"👤 {ledger.CustomerName}").FontSize(11).Bold().FontColor("#0F172A");
                            if (!string.IsNullOrWhiteSpace(ledger.CustomerPhone))
                                c.Item().PaddingTop(1).Text($"📞 {ledger.CustomerPhone}").FontSize(8.5f).FontColor("#334155");
                            if (!string.IsNullOrWhiteSpace(ledger.CustomerAddress))
                                c.Item().PaddingTop(1).Text($"📍 {ledger.CustomerAddress}").FontSize(8).FontColor("#64748B");
                        });

                        row.ConstantItem(8);

                        // KPI 1: Total Billed
                        row.RelativeItem(1).Background("#EFF6FF").Border(1).BorderColor("#BFDBFE").Padding(8).Column(c =>
                        {
                            c.Item().Text("Total Purchases (Dr)").FontSize(7.5f).FontColor("#1E40AF").Bold();
                            c.Item().PaddingTop(2).Text(ledger.Summary.FormattedTotalDebit).FontSize(11).Bold().FontColor("#1D4ED8");
                            c.Item().PaddingTop(1).Text($"{ledger.Summary.TotalInvoicesCount} Invoices").FontSize(7).FontColor("#60A5FA");
                        });

                        row.ConstantItem(8);

                        // KPI 2: Total Paid
                        row.RelativeItem(1).Background("#F0FDF4").Border(1).BorderColor("#BBF7D0").Padding(8).Column(c =>
                        {
                            c.Item().Text("Total Received (Cr)").FontSize(7.5f).FontColor("#166534").Bold();
                            c.Item().PaddingTop(2).Text(ledger.Summary.FormattedTotalCredit).FontSize(11).Bold().FontColor("#15803D");
                            c.Item().PaddingTop(1).Text($"{ledger.Summary.TotalPaymentsCount} Payments").FontSize(7).FontColor("#4ADE80");
                        });

                        row.ConstantItem(8);

                        // KPI 3: Net Balance
                        string balBg = ledger.Summary.HasOutstanding ? "#FFF7ED" : "#F8FAFC";
                        string balBorder = ledger.Summary.HasOutstanding ? "#FED7AA" : "#E2E8F0";
                        string balColor = ledger.Summary.HasOutstanding ? "#C2410C" : "#0F172A";

                        row.RelativeItem(1.2f).Background(balBg).Border(1).BorderColor(balBorder).Padding(8).Column(c =>
                        {
                            c.Item().Text("Outstanding Balance").FontSize(7.5f).FontColor(balColor).Bold();
                            c.Item().PaddingTop(2).Text(ledger.Summary.FormattedCurrentBalance).FontSize(11).Bold().FontColor(balColor);
                            c.Item().PaddingTop(1).Text(ledger.Summary.HasOutstanding ? "Payment Due" : "Account Cleared").FontSize(7).FontColor("#64748B");
                        });
                    });

                    header.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor("#CBD5E1");
                });

                // Content Table
                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(70);  // Date
                        columns.ConstantColumn(45);  // Type
                        columns.ConstantColumn(85);  // Ref
                        columns.RelativeColumn();    // Description & Items
                        columns.ConstantColumn(65);  // Debit
                        columns.ConstantColumn(65);  // Credit
                        columns.ConstantColumn(75);  // Running Balance
                    });

                    // Header Row
                    table.Header(header =>
                    {
                        header.Cell().Element(StyleTableHeader).Text("Date");
                        header.Cell().Element(StyleTableHeader).Text("Type");
                        header.Cell().Element(StyleTableHeader).Text("Reference");
                        header.Cell().Element(StyleTableHeader).Text("Particulars / Item Details");
                        header.Cell().Element(StyleTableHeader).AlignRight().Text("Debit (₨)");
                        header.Cell().Element(StyleTableHeader).AlignRight().Text("Credit (₨)");
                        header.Cell().Element(StyleTableHeader).AlignRight().Text("Balance (₨)");
                    });

                    // Opening Balance row if applicable
                    if (ledger.OpeningBalance != 0)
                    {
                        table.Cell().Element(StyleTableCell).Text("—");
                        table.Cell().Element(StyleTableCell).Text("OP-BAL").Bold();
                        table.Cell().Element(StyleTableCell).Text("—");
                        table.Cell().Element(StyleTableCell).Text("Opening Balance Brought Forward").Italic();
                        table.Cell().Element(StyleTableCell).AlignRight().Text(ledger.OpeningBalance > 0 ? $"PKR {ledger.OpeningBalance:N0}" : "—");
                        table.Cell().Element(StyleTableCell).AlignRight().Text(ledger.OpeningBalance < 0 ? $"PKR {Math.Abs(ledger.OpeningBalance):N0}" : "—");
                        table.Cell().Element(StyleTableCell).AlignRight().Text($"PKR {Math.Abs(ledger.OpeningBalance):N0} {(ledger.OpeningBalance > 0 ? "Dr" : "Cr")}").Bold();
                    }

                    foreach (var entry in ledger.Entries)
                    {
                        table.Cell().Element(StyleTableCell).Text(entry.Date.ToString("yyyy-MM-dd HH:mm")).FontSize(8);
                        
                        string typeLabel = entry.EntryType switch
                        {
                            LedgerEntryType.Invoice => "Invoice",
                            LedgerEntryType.Payment => "Payment",
                            LedgerEntryType.ReturnOrRefund => "Return",
                            _ => "Adj"
                        };
                        table.Cell().Element(StyleTableCell).Text(typeLabel).Bold();

                        table.Cell().Element(StyleTableCell).Text(entry.Reference).FontSize(8);

                        // Particulars & Item list breakdown
                        table.Cell().Element(StyleTableCell).Column(col =>
                        {
                            col.Item().Text(entry.Description).Bold().FontSize(8.5f);
                            if (entry.Items != null && entry.Items.Any())
                            {
                                foreach (var itm in entry.Items)
                                {
                                    string vText = !string.IsNullOrWhiteSpace(itm.VariantDetails) ? $" [{itm.VariantDetails}]" : "";
                                    col.Item().PaddingTop(1).Text($"• {itm.Quantity}x {itm.ProductName}{vText} @ ₨ {itm.UnitPrice:N0} = ₨ {itm.TotalPrice:N0}")
                                        .FontSize(7.5f).FontColor("#475569");
                                }
                            }
                        });

                        table.Cell().Element(StyleTableCell).AlignRight().Text(entry.Debit > 0 ? $"{entry.Debit:N0}" : "—")
                            .FontColor(entry.Debit > 0 ? "#0F172A" : "#94A3B8");

                        table.Cell().Element(StyleTableCell).AlignRight().Text(entry.Credit > 0 ? $"{entry.Credit:N0}" : "—")
                            .FontColor(entry.Credit > 0 ? "#16A34A" : "#94A3B8").Bold();

                        string balSuffix = entry.RunningBalance > 0 ? " Dr" : entry.RunningBalance < 0 ? " Cr" : "";
                        table.Cell().Element(StyleTableCell).AlignRight().Text($"{Math.Abs(entry.RunningBalance):N0}{balSuffix}")
                            .Bold().FontColor(entry.RunningBalance > 0 ? "#C2410C" : "#0F172A");
                    }

                    // Total Row
                    table.Cell().ColumnSpan(4).Element(StyleTableTotalCell).Text("Total Summary").Bold();
                    table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"₨ {ledger.Summary.TotalDebit:N0}").Bold();
                    table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"₨ {ledger.Summary.TotalCredit:N0}").Bold().FontColor("#16A34A");
                    table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"₨ {Math.Abs(ledger.Summary.CurrentBalance):N0} {(ledger.Summary.CurrentBalance > 0 ? "Dr" : "Nil")}").Bold().FontColor("#C2410C");
                });

                // Footer
                page.Footer().Column(fCol =>
                {
                    fCol.Item().LineHorizontal(0.5f).LineColor("#CBD5E1");
                    fCol.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text("CONFIDENTIAL • System Generated Customer Account Ledger Statement")
                            .FontSize(7.5f).FontColor("#94A3B8");

                        row.RelativeItem().AlignRight().Text(text =>
                        {
                            text.Span("Page ").FontSize(8).FontColor("#94A3B8");
                            text.CurrentPageNumber().FontSize(8).FontColor("#0F172A").Bold();
                            text.Span(" of ").FontSize(8).FontColor("#94A3B8");
                            text.TotalPages().FontSize(8).FontColor("#0F172A").Bold();
                        });
                    });
                });
            });
        });

        using var memoryStream = new MemoryStream();
        document.GeneratePdf(memoryStream);
        return Task.FromResult(memoryStream.ToArray());
    }

    public Task<byte[]> GenerateCustomerSummaryLedgerPdfBytesAsync(
        CustomerLedgerDto ledger,
        string businessName,
        string businessPhone,
        string businessAddress,
        string generatedBy)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#1E293B"));

                // Header
                page.Header().Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        RenderHeaderLogo(row, ResolveReportLogoBytes(null));

                        row.RelativeItem(3).Column(col =>
                        {
                            col.Item().Text(string.IsNullOrWhiteSpace(businessName) ? "Walk & Wear Mall" : businessName.ToUpper())
                                .FontSize(15).Bold().FontColor("#0F172A");

                            var bInfo = new List<string>();
                            if (!string.IsNullOrWhiteSpace(businessPhone)) bInfo.Add($"📞 {businessPhone}");
                            if (!string.IsNullOrWhiteSpace(businessAddress)) bInfo.Add($"📍 {businessAddress}");
                            if (bInfo.Any())
                            {
                                col.Item().PaddingTop(2).Text(string.Join("   •   ", bInfo))
                                    .FontSize(8).FontColor("#64748B");
                            }

                            col.Item().PaddingTop(4).Text("CUSTOMER STATEMENT OF ACCOUNT (SUMMARY)")
                                .FontSize(11).Bold().FontColor("#4F46E5");
                        });

                        row.RelativeItem(2).AlignRight().Column(col =>
                        {
                            col.Item().Text($"Date: {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#64748B");
                            col.Item().Text($"User: {generatedBy}").FontSize(8).FontColor("#64748B");

                            string periodText = (ledger.DateFrom.HasValue || ledger.DateTo.HasValue)
                                ? $"Period: {(ledger.DateFrom?.ToString("yyyy-MM-dd") ?? "Beginning")} to {(ledger.DateTo?.ToString("yyyy-MM-dd") ?? "Present")}"
                                : "Period: All Time";
                            col.Item().PaddingTop(2).Text(periodText).FontSize(8).Bold().FontColor("#0F172A");
                        });
                    });

                    // Customer info bar
                    header.Item().PaddingTop(8).Background("#F8FAFC").Border(1).BorderColor("#CBD5E1").Padding(8).Row(r =>
                    {
                        r.RelativeItem(2).Column(c =>
                        {
                            c.Item().Text($"Customer: {ledger.CustomerName}").FontSize(10.5f).Bold().FontColor("#0F172A");
                            if (!string.IsNullOrWhiteSpace(ledger.CustomerPhone))
                                c.Item().PaddingTop(1).Text($"Phone: {ledger.CustomerPhone}").FontSize(8.5f).FontColor("#334155");
                        });

                        r.RelativeItem(1).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Total Billed: {ledger.Summary.FormattedTotalDebit}").FontSize(8.5f).Bold();
                            c.Item().Text($"Total Paid: {ledger.Summary.FormattedTotalCredit}").FontSize(8.5f).FontColor("#16A34A").Bold();
                            c.Item().Text($"Balance Due: {ledger.Summary.FormattedCurrentBalance}").FontSize(9.5f).FontColor(ledger.Summary.HasOutstanding ? "#C2410C" : "#16A34A").Bold();
                        });
                    });

                    header.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor("#CBD5E1");
                });

                // Content Table
                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(80);   // Date
                        columns.ConstantColumn(60);   // Type
                        columns.ConstantColumn(100);  // Reference
                        columns.RelativeColumn();     // Description
                        columns.ConstantColumn(75);   // Debit
                        columns.ConstantColumn(75);   // Credit
                        columns.ConstantColumn(85);   // Balance
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(StyleTableHeader).Text("Date");
                        header.Cell().Element(StyleTableHeader).Text("Type");
                        header.Cell().Element(StyleTableHeader).Text("Reference");
                        header.Cell().Element(StyleTableHeader).Text("Description");
                        header.Cell().Element(StyleTableHeader).AlignRight().Text("Debit (₨)");
                        header.Cell().Element(StyleTableHeader).AlignRight().Text("Credit (₨)");
                        header.Cell().Element(StyleTableHeader).AlignRight().Text("Balance (₨)");
                    });

                    if (ledger.OpeningBalance != 0)
                    {
                        table.Cell().Element(StyleTableCell).Text("—");
                        table.Cell().Element(StyleTableCell).Text("OP-BAL").Bold();
                        table.Cell().Element(StyleTableCell).Text("—");
                        table.Cell().Element(StyleTableCell).Text("Opening Balance").Italic();
                        table.Cell().Element(StyleTableCell).AlignRight().Text(ledger.OpeningBalance > 0 ? $"{ledger.OpeningBalance:N0}" : "—");
                        table.Cell().Element(StyleTableCell).AlignRight().Text(ledger.OpeningBalance < 0 ? $"{Math.Abs(ledger.OpeningBalance):N0}" : "—");
                        table.Cell().Element(StyleTableCell).AlignRight().Text($"{Math.Abs(ledger.OpeningBalance):N0} {(ledger.OpeningBalance > 0 ? "Dr" : "Cr")}").Bold();
                    }

                    foreach (var entry in ledger.Entries)
                    {
                        table.Cell().Element(StyleTableCell).Text(entry.Date.ToString("yyyy-MM-dd HH:mm")).FontSize(8);
                        
                        string typeLabel = entry.EntryType switch
                        {
                            LedgerEntryType.Invoice => "Invoice",
                            LedgerEntryType.Payment => "Payment",
                            LedgerEntryType.ReturnOrRefund => "Return",
                            _ => "Adj"
                        };
                        table.Cell().Element(StyleTableCell).Text(typeLabel).Bold();
                        table.Cell().Element(StyleTableCell).Text(entry.Reference).FontSize(8.5f);
                        table.Cell().Element(StyleTableCell).Text(entry.Description).FontSize(8.5f);

                        table.Cell().Element(StyleTableCell).AlignRight().Text(entry.Debit > 0 ? $"{entry.Debit:N0}" : "—");
                        table.Cell().Element(StyleTableCell).AlignRight().Text(entry.Credit > 0 ? $"{entry.Credit:N0}" : "—").FontColor(entry.Credit > 0 ? "#16A34A" : "#94A3B8").Bold();

                        string balSuffix = entry.RunningBalance > 0 ? " Dr" : entry.RunningBalance < 0 ? " Cr" : "";
                        table.Cell().Element(StyleTableCell).AlignRight().Text($"{Math.Abs(entry.RunningBalance):N0}{balSuffix}")
                            .Bold().FontColor(entry.RunningBalance > 0 ? "#C2410C" : "#0F172A");
                    }

                    // Total Row
                    table.Cell().ColumnSpan(4).Element(StyleTableTotalCell).Text("Total Summary").Bold();
                    table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"₨ {ledger.Summary.TotalDebit:N0}").Bold();
                    table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"₨ {ledger.Summary.TotalCredit:N0}").Bold().FontColor("#16A34A");
                    table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"₨ {Math.Abs(ledger.Summary.CurrentBalance):N0} {(ledger.Summary.CurrentBalance > 0 ? "Dr" : "Nil")}").Bold().FontColor("#C2410C");
                });

                // Footer
                page.Footer().Column(fCol =>
                {
                    fCol.Item().LineHorizontal(0.5f).LineColor("#CBD5E1");
                    fCol.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text("CONFIDENTIAL • System Generated Statement • Walk & Wear Mall")
                            .FontSize(7.5f).FontColor("#94A3B8");

                        row.RelativeItem().AlignRight().Text(text =>
                        {
                            text.Span("Page ").FontSize(8).FontColor("#94A3B8");
                            text.CurrentPageNumber().FontSize(8).FontColor("#0F172A").Bold();
                            text.Span(" of ").FontSize(8).FontColor("#94A3B8");
                            text.TotalPages().FontSize(8).FontColor("#0F172A").Bold();
                        });
                    });
                });
            });
        });

        using var memoryStream = new MemoryStream();
        document.GeneratePdf(memoryStream);
        return Task.FromResult(memoryStream.ToArray());
    }

    public Task<byte[]> GenerateVendorDetailedLedgerPdfBytesAsync(
        VendorLedgerDto ledger,
        string businessName,
        string businessPhone,
        string businessAddress,
        string generatedBy)
        => GenerateVendorLedgerPdfInternalAsync(ledger, businessName, businessPhone, businessAddress, generatedBy, includeItemBreakdown: true);

    public Task<byte[]> GenerateVendorSummaryLedgerPdfBytesAsync(
        VendorLedgerDto ledger,
        string businessName,
        string businessPhone,
        string businessAddress,
        string generatedBy)
        => GenerateVendorLedgerPdfInternalAsync(ledger, businessName, businessPhone, businessAddress, generatedBy, includeItemBreakdown: false);

    private Task<byte[]> GenerateVendorLedgerPdfInternalAsync(
        VendorLedgerDto ledger,
        string businessName,
        string businessPhone,
        string businessAddress,
        string generatedBy,
        bool includeItemBreakdown)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.4f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#1E293B"));

                page.Header().Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        RenderHeaderLogo(row, ResolveReportLogoBytes(null));

                        row.RelativeItem(3).Column(col =>
                        {
                            col.Item().Text(string.IsNullOrWhiteSpace(businessName) ? "Walk & Wear Mall" : businessName.ToUpper())
                                .FontSize(15).Bold().FontColor("#0F172A");

                            var bInfo = new List<string>();
                            if (!string.IsNullOrWhiteSpace(businessPhone)) bInfo.Add($"Phone: {businessPhone}");
                            if (!string.IsNullOrWhiteSpace(businessAddress)) bInfo.Add(businessAddress);
                            if (bInfo.Count > 0)
                                col.Item().Text(string.Join("  |  ", bInfo)).FontSize(8).FontColor("#64748B");
                        });

                        row.RelativeItem(2).AlignRight().Column(col =>
                        {
                            col.Item().Text(includeItemBreakdown ? "DETAILED VENDOR LEDGER" : "VENDOR SUMMARY STATEMENT")
                                .FontSize(13).Bold().FontColor("#1F2A44");
                            col.Item().Text($"Generated: {DateTime.Now:dd MMM yyyy, hh:mm tt}")
                                .FontSize(8).FontColor("#64748B");
                            col.Item().Text($"By: {generatedBy}")
                                .FontSize(8).FontColor("#64748B");
                        });
                    });

                    header.Item().PaddingVertical(6).LineHorizontal(1.5f).LineColor("#1F2A44");
                });

                page.Content().Column(col =>
                {
                    col.Item().Background("#F8FAFC").Border(1).BorderColor("#CBD5E1").Padding(10).Row(row =>
                    {
                        row.RelativeItem(2).Column(c =>
                        {
                            c.Item().Text("VENDOR / SUPPLIER DETAILS").FontSize(8).Bold().FontColor("#64748B");
                            c.Item().PaddingTop(2).Text(ledger.SupplierName).FontSize(12).Bold().FontColor("#0F172A");
                            if (!string.IsNullOrWhiteSpace(ledger.SupplierOf))
                                c.Item().Text($"Category / Goods: {ledger.SupplierOf}").FontSize(8.5f).FontColor("#334155");
                            if (!string.IsNullOrWhiteSpace(ledger.Phone))
                                c.Item().Text($"Phone: {ledger.Phone}").FontSize(8.5f).FontColor("#334155");
                            if (!string.IsNullOrWhiteSpace(ledger.Address))
                                c.Item().Text($"Address: {ledger.Address}").FontSize(8.5f).FontColor("#334155");
                        });

                        row.RelativeItem(1).AlignRight().Column(c =>
                        {
                            c.Item().Text("STATEMENT PERIOD").FontSize(8).Bold().FontColor("#64748B");
                            string pStr = (ledger.DateFrom.HasValue && ledger.DateTo.HasValue)
                                ? $"{ledger.DateFrom.Value:dd MMM yyyy} — {ledger.DateTo.Value:dd MMM yyyy}"
                                : "All Time";
                            c.Item().PaddingTop(2).Text(pStr).FontSize(9).Bold().FontColor("#0F172A");
                            if (ledger.DueDate.HasValue)
                                c.Item().PaddingTop(2).Text($"Due Date: {ledger.DueDate.Value:dd MMM yyyy}").FontSize(8.5f).FontColor("#475569");
                        });
                    });

                    col.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Element(c => RenderKpiCard(
                            c,
                            "TOTAL BILLS (DR)",
                            $"PKR {ledger.Summary.TotalBills:N0}",
                            $"{ledger.Summary.TotalBillsCount} Bills",
                            "#1F2A44",
                            "#F8FAFC"));
                        row.ConstantItem(8);
                        row.RelativeItem().Element(c => RenderKpiCard(
                            c,
                            "TOTAL PAID (CR)",
                            $"PKR {ledger.Summary.TotalPaid:N0}",
                            $"{ledger.Summary.TotalPaymentsCount} Payments",
                            "#16A34A",
                            "#F0FDF4"));
                        row.ConstantItem(8);
                        string balColor = ledger.Summary.CurrentPayable > 0 ? "#DC2626" : "#16A34A";
                        string balBg = ledger.Summary.CurrentPayable > 0 ? "#FEF2F2" : "#F0FDF4";
                        row.RelativeItem().Element(c => RenderKpiCard(
                            c,
                            "NET PAYABLE BALANCE",
                            ledger.Summary.FormattedCurrentPayable,
                            ledger.OpeningBalance != 0 ? $"Opening: PKR {ledger.OpeningBalance:N0}" : "Current Standing",
                            balColor,
                            balBg));
                    });

                    col.Item().PaddingTop(12).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(68);
                            columns.ConstantColumn(82);
                            columns.RelativeColumn(2.4f);
                            columns.ConstantColumn(72);
                            columns.ConstantColumn(72);
                            columns.ConstantColumn(85);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(StyleTableHeader).Text("Date");
                            header.Cell().Element(StyleTableHeader).Text("Reference");
                            header.Cell().Element(StyleTableHeader).Text("Description");
                            header.Cell().Element(StyleTableHeader).AlignRight().Text("Bill (Dr)");
                            header.Cell().Element(StyleTableHeader).AlignRight().Text("Paid (Cr)");
                            header.Cell().Element(StyleTableHeader).AlignRight().Text("Balance");
                        });

                        if (ledger.OpeningBalance != 0)
                        {
                            table.Cell().Element(StyleTableCell).Text("—");
                            table.Cell().Element(StyleTableCell).Text("OPENING");
                            table.Cell().Element(StyleTableCell).Text("Opening Balance Brought Forward").Italic();
                            table.Cell().Element(StyleTableCell).AlignRight().Text("—");
                            table.Cell().Element(StyleTableCell).AlignRight().Text("—");
                            table.Cell().Element(StyleTableCell).AlignRight().Text($"PKR {ledger.OpeningBalance:N0}").Bold();
                        }

                        foreach (var entry in ledger.Entries)
                        {
                            table.Cell().Element(StyleTableCell).Text(entry.Date.ToString("dd MMM yy"));
                            table.Cell().Element(StyleTableCell).Text(entry.Reference);
                            table.Cell().Element(StyleTableCell).Column(descCol =>
                            {
                                descCol.Item().Text(entry.Description).FontSize(8.5f);
                                if (includeItemBreakdown && entry.Items != null && entry.Items.Count > 0)
                                {
                                    foreach (var item in entry.Items)
                                    {
                                        string vTxt = string.IsNullOrWhiteSpace(item.VariantDetails) ? "" : $" ({item.VariantDetails})";
                                        descCol.Item().PaddingLeft(8).Text($"• {item.ProductName}{vTxt} × {item.Quantity} @ {item.UnitPrice:N0} = {item.TotalPrice:N0}")
                                            .FontSize(7.5f).FontColor("#64748B");
                                    }
                                }
                            });
                            table.Cell().Element(StyleTableCell).AlignRight().Text(entry.FormattedDebit);
                            table.Cell().Element(StyleTableCell).AlignRight().Text(entry.FormattedCredit);
                            table.Cell().Element(StyleTableCell).AlignRight().Text(entry.FormattedRunningBalance).Bold();
                        }

                        table.Cell().ColumnSpan(3).Element(StyleTableTotalCell).Text("TOTALS");
                        table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"PKR {ledger.Summary.TotalBills:N0}");
                        table.Cell().Element(StyleTableTotalCell).AlignRight().Text($"PKR {ledger.Summary.TotalPaid:N0}");
                        table.Cell().Element(StyleTableTotalCell).AlignRight().Text(ledger.Summary.FormattedCurrentPayable);
                    });
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text("CONFIDENTIAL • System Generated Vendor Statement • Walk & Wear Mall")
                        .FontSize(7.5f).FontColor("#94A3B8");
                    row.ConstantItem(80).AlignRight().Text(x =>
                    {
                        x.Span("Page ").FontSize(7.5f).FontColor("#94A3B8");
                        x.CurrentPageNumber().FontSize(7.5f).FontColor("#64748B");
                        x.Span(" of ").FontSize(7.5f).FontColor("#94A3B8");
                        x.TotalPages().FontSize(7.5f).FontColor("#64748B");
                    });
                });
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }

    private static void RenderKpiCard(
        IContainer container,
        string title,
        string mainValue,
        string subtitle,
        string accentColor,
        string bgColor)
    {
        container
            .Background(bgColor)
            .Border(1)
            .BorderColor("#CBD5E1")
            .Padding(8)
            .Column(col =>
            {
                col.Item().Text(title).FontSize(8.5f).FontColor("#64748B").Bold();
                col.Item().PaddingTop(2).Text(mainValue).FontSize(13).Bold().FontColor(accentColor);
                col.Item().PaddingTop(2).Text(subtitle).FontSize(7.5f).FontColor("#64748B");
            });
    }

    private static IContainer StyleTableHeader(IContainer container)
    {
        return container
            .Background("#F1F5F9")
            .BorderBottom(1.5f)
            .BorderColor("#CBD5E1")
            .Padding(5)
            .DefaultTextStyle(x => x.Bold().FontSize(8.5f).FontColor("#0F172A"));
    }

    private static IContainer StyleTableCell(IContainer container)
    {
        return container
            .BorderBottom(0.5f)
            .BorderColor("#E2E8F0")
            .Padding(5)
            .DefaultTextStyle(x => x.FontSize(8.5f).FontColor("#334155"));
    }

    private static byte[]? ResolveReportLogoBytes(string? logoBase64)
    {
        if (!string.IsNullOrWhiteSpace(logoBase64))
        {
            try
            {
                var raw = logoBase64.Contains(",") ? logoBase64.Split(',')[1] : logoBase64;
                return Convert.FromBase64String(raw);
            }
            catch { }
        }

        try
        {
            var candidates = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo", "WWM-logo-bgR.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "logo", "WWM-logo-bgR.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo", "WWM-logo.png"),
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "assets", "logo", "WWM-logo-bgR.png")),
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "assets", "logo", "WWM-logo.png"))
            };
            foreach (var path in candidates)
            {
                if (File.Exists(path))
                    return File.ReadAllBytes(path);
            }
        }
        catch { }

        return null;
    }

    private static void RenderHeaderLogo(RowDescriptor row, byte[]? logoBytes)
    {
        if (logoBytes == null || logoBytes.Length == 0) return;

        row.ConstantItem(92).Height(78).PaddingRight(10).AlignMiddle().Image(logoBytes).FitArea();
    }

    private static IContainer StyleTableTotalCell(IContainer container)
    {
        return container
            .Background("#F8FAFC")
            .BorderTop(1.5f)
            .BorderBottom(1.5f)
            .BorderColor("#94A3B8")
            .Padding(5)
            .DefaultTextStyle(x => x.Bold().FontSize(8.5f).FontColor("#0F172A"));
    }
}
