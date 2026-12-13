using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Services;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;
using Xunit;

namespace POSBilling.Tests;

public class ReportProfitAnalysisTests
{
    private (POSBillingDbContext Context, SqliteConnection Connection) CreateInMemoryDbContext()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<POSBillingDbContext>()
            .UseSqlite(connection)
            .Options;
        var context = new POSBillingDbContext(options);
        context.Database.EnsureCreated();

        var user = new User
        {
            Id = 1,
            Username = "admin",
            PasswordHash = "hash",
            FullName = "Administrator",
            Role = UserRole.Owner,
            IsActive = true
        };
        var category = new Category { Id = 1, Name = "Sports Gear" };
        context.Users.Add(user);
        context.Categories.Add(category);
        context.SaveChanges();

        return (context, connection);
    }

    [Fact]
    public async Task Scenario1_StandardProducts_WithoutVariants_VerifiesProfitFormulas()
    {
        // Product 1: Bat (Cost: 600, Sell: 1000)
        // Product 2: Ball (Cost: 200, Sell: 350)
        // Sale: 2 Bats + 3 Balls = (2 * 1000) + (3 * 350) = 2000 + 1050 = 3050 Subtotal
        // Discount: 50
        // Expected Revenue: 3000
        // Expected Cost: (2 * 600) + (3 * 200) = 1200 + 600 = 1800
        // Expected Gross Profit: 3000 - 1800 = 1200
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var p1 = new Product { Id = 1, CategoryId = 1, Name = "Bat", PurchasePrice = 600m, SellingPrice = 1000m, CurrentStock = 10 };
            var p2 = new Product { Id = 2, CategoryId = 1, Name = "Ball", PurchasePrice = 200m, SellingPrice = 350m, CurrentStock = 20 };
            context.Products.AddRange(p1, p2);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var expenseRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);
            var reportService = new ReportService(saleRepo, productRepo, expenseRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer 1",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 2, UnitPrice: 1000m, DiscountPercent: 0),
                    new CreateSaleItemDto(ProductId: 2, Quantity: 3, UnitPrice: 350m, DiscountPercent: 0)
                },
                DiscountAmount: 50m,
                TaxPercent: 0m,
                PaidAmount: 3000m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var createdSale = await saleService.CreateSaleAsync(saleDto);

            // Fetch Profit Report
            var profitReport = (await reportService.GetDailyProfitReportAsync(DateTime.Today, DateTime.Today)).ToList();
            Assert.Single(profitReport);
            var dayReport = profitReport[0];

            Assert.Equal(5, dayReport.ItemsSold); // 2 + 3
            Assert.Equal(3000m, dayReport.Revenue); // 3050 - 50
            Assert.Equal(1800m, dayReport.Cost); // 1200 + 600
            Assert.Equal(1200m, dayReport.Profit); // 3000 - 1800
            Assert.Equal(40m, dayReport.ProfitMargin); // (1200 / 3000) * 100 = 40%

            // Fetch Dashboard Summary
            var dashboard = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            Assert.Equal(1200m, dashboard.RawProfit); // Net Product Revenue (3000) - Cost (1800)
            Assert.Equal(3000m, dashboard.GrandTotal);
        }
    }

    [Fact]
    public async Task Scenario2_MultiVariantProducts_WithDifferentVariantPricesAndCosts_VerifiesProfit()
    {
        // Product: Dumbbells (Base Cost: 300, Base Sell: 500)
        // Variant A (1kg): Size: "1kg", Cost: 400, AddPrice: 100 (Sell: 600)
        // Variant B (5kg): Size: "5kg", Cost: 1500, AddPrice: 1200 (Sell: 1700)
        // Sale: 2x 1kg (600 ea, cost 400 ea) + 1x 5kg (1700 ea, cost 1500 ea)
        // Total Units = 3
        // SubTotal = (2 * 600) + (1 * 1700) = 1200 + 1700 = 2900
        // Expected Cost = (2 * 400) + (1 * 1500) = 800 + 1500 = 2300
        // Expected Profit = 2900 - 2300 = 600
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 10,
                CategoryId = 1,
                Name = "Hex Dumbbell",
                PurchasePrice = 300m,
                SellingPrice = 500m,
                CurrentStock = 50,
                Unit = "Pcs"
            };
            context.Products.Add(product);
            context.SaveChanges();

            var v1 = new ProductVariant
            {
                Id = 101,
                ProductId = 10,
                Size = "1kg",
                Color = "Black",
                PurchasePrice = 400m,
                AdditionalPrice = 100m,
                CurrentStock = 20
            };
            var v2 = new ProductVariant
            {
                Id = 102,
                ProductId = 10,
                Size = "5kg",
                Color = "Black",
                PurchasePrice = 1500m,
                AdditionalPrice = 1200m,
                CurrentStock = 10
            };
            context.ProductVariants.AddRange(v1, v2);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var expenseRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);
            var reportService = new ReportService(saleRepo, productRepo, expenseRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Gym Buyer",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(
                        ProductId: 10,
                        Quantity: 3,
                        UnitPrice: 2900m / 3m, // composite
                        DiscountPercent: 0,
                        VariantBreakdown: new List<VariantBreakdownDto>
                        {
                            new VariantBreakdownDto(101, 2, 600m, "1kg", "Black"),
                            new VariantBreakdownDto(102, 1, 1700m, "5kg", "Black")
                        }
                    )
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 2900m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var createdSale = await saleService.CreateSaleAsync(saleDto);

            // Verify cost snapshotted correctly on SaleItem
            var saleItem = createdSale.Items[0];
            Assert.Equal(2300m, saleItem.TotalCost); // 800 + 1500

            // Verify Daily Profit Report
            var profitReport = (await reportService.GetDailyProfitReportAsync(DateTime.Today, DateTime.Today)).ToList();
            Assert.Single(profitReport);
            var dayReport = profitReport[0];

            Assert.Equal(3, dayReport.ItemsSold);
            Assert.Equal(2900m, dayReport.Revenue);
            Assert.Equal(2300m, dayReport.Cost);
            Assert.Equal(600m, dayReport.Profit);
            Assert.Equal(Math.Round((600m / 2900m) * 100, 2), Math.Round(dayReport.ProfitMargin, 2)); // ~20.69%
        }
    }

    [Fact]
    public async Task Scenario3_OutsourceItem_CustomCostAndPrice_VerifiesProfit()
    {
        // Outsource Item: Custom Trophy
        // Selling Price = 5000, Outsource Cost = 3500
        // Expected Profit = 5000 - 3500 = 1500
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var expenseRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);
            var reportService = new ReportService(saleRepo, productRepo, expenseRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Tournament Sponsor",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(
                        ProductId: null,
                        Quantity: 1,
                        UnitPrice: 5000m,
                        DiscountPercent: 0,
                        IsOutsourced: true,
                        OutsourceItemName: "Custom Gold Trophy",
                        OutsourceSupplier: "Al-Rehman Medals",
                        UnitCost: 3500m,
                        IsCostSettled: true
                    )
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 5000m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var createdSale = await saleService.CreateSaleAsync(saleDto);
            Assert.Equal(3500m, createdSale.Items[0].TotalCost);

            var profitReport = (await reportService.GetDailyProfitReportAsync(DateTime.Today, DateTime.Today)).ToList();
            Assert.Single(profitReport);
            var dayReport = profitReport[0];

            Assert.Equal(1, dayReport.ItemsSold);
            Assert.Equal(5000m, dayReport.Revenue);
            Assert.Equal(3500m, dayReport.Cost);
            Assert.Equal(1500m, dayReport.Profit);
            Assert.Equal(30m, dayReport.ProfitMargin); // (1500 / 5000) * 100 = 30%
        }
    }

    [Fact]
    public async Task Scenario4_Comparison_ReportService_Vs_ReportPdfService_IdentifiesDiscrepancies()
    {
        // Test with Discount, Tax, and PreviousPending
        // Product: Racket (Cost: 1500, Sell: 2500)
        // Quantity: 2 => Subtotal = 5000, Total Cost = 3000
        // Discount: 200 => SubTotal - Discount = 4800
        // Tax (10%): 5000 * 0.10 = 500
        // PrevPending: 700
        // TotalAmount = 5000 - 200 + 500 + 700 = 6000
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var p = new Product { Id = 5, CategoryId = 1, Name = "Tennis Racket", PurchasePrice = 1500m, SellingPrice = 2500m, CurrentStock = 10 };
            context.Products.Add(p);
            context.Expenses.Add(new Expense { Id = 1, Description = "Electricity", Amount = 400m, ExpenseDate = DateTime.Today, IsAdjusted = true });
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var expenseRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);
            var reportService = new ReportService(saleRepo, productRepo, expenseRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Player",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 5, Quantity: 2, UnitPrice: 2500m, DiscountPercent: 0)
                },
                DiscountAmount: 200m,
                TaxPercent: 10m,
                PaidAmount: 6000m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true,
                ReturnAmount: 0m,
                PreviousPendingAmount: 700m
            );

            await saleService.CreateSaleAsync(saleDto);

            // 1. ReportService: Daily Profit Report
            var dailyProfit = (await reportService.GetDailyProfitReportAsync(DateTime.Today, DateTime.Today)).First();
            // Revenue in DailyProfitReport = SubTotal - DiscountAmount = 5000 - 200 = 4800
            // Cost = 3000
            // Profit = 4800 - 3000 = 1800
            Assert.Equal(4800m, dailyProfit.Revenue);
            Assert.Equal(3000m, dailyProfit.Cost);
            Assert.Equal(1800m, dailyProfit.Profit);

            // 2. ReportService: Dashboard Summary
            var dashboard = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            // Now RawProfit correctly accounts for discount:
            // Net Product Revenue = 5000 - 200 = 4800
            // Cost of Goods = 3000
            // RawProfit = 4800 - 3000 = 1800
            // AdjustedExpenses = 400
            // NetProfit = RawProfit - AdjustedExpenses = 1800 - 400 = 1400
            Assert.Equal(6000m, dashboard.GrandTotal);
            Assert.Equal(1800m, dashboard.RawProfit);
            Assert.Equal(1400m, dashboard.NetProfit);

            // 3. ReportPdfService:
            var pdfService = new ReportPdfService(context);
            var pdfData = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Admin", new ReportExportOptions());
            
            // Now ReportPdfService also matches standard net sales and true product costs:
            // GrossSales = 6000 (total invoiced)
            // NetSales = 4800
            // TotalCostOfGoods = 3000
            // RawProfit = 4800 - 3000 = 1800!
            // NetProfit = 1800 - 400 = 1400!
            Assert.Equal(6000m, pdfData.Financials.GrossSales);
            Assert.Equal(4800m, pdfData.Financials.NetSales);
            Assert.Equal(3000m, pdfData.Financials.TotalCostOfGoods);
            Assert.Equal(1800m, pdfData.Financials.RawProfit);
            Assert.Equal(1400m, pdfData.Financials.NetProfit);
            Assert.Equal(6000m, dashboard.CashSales);
            Assert.Equal(5600m, dashboard.NetCashInDrawer); // 6000 Cash - 400 Expense = 5600
            Assert.Equal(5600m, pdfData.Financials.NetCashInDrawer);
        }
    }

    [Fact]
    public async Task Scenario5_UserCase_CashInDrawer_And_NetProfit_Verification()
    {
        // User's exact scenario:
        // 2 Sales made with Cash:
        // Sale 1: Cost 100, Sold for 150 => Profit 50
        // Sale 2: Cost 150, Sold for 250 => Profit 100
        // Total Cash Sales = 150 + 250 = 400
        // Total Raw Profit = 50 + 100 = 150
        // Expense created: 100 Rs, Adjusted from Today's Sales
        // Clean Net Profit = 150 - 100 = 50
        // Gross Cash Sales = 400
        // Net Cash in Drawer = 400 - 100 = 300
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product1 = new Product { Id = 1, CategoryId = 1, Name = "Grip Tape", PurchasePrice = 100m, SellingPrice = 150m, CurrentStock = 20 };
            var product2 = new Product { Id = 2, CategoryId = 1, Name = "Shuttlecock Box", PurchasePrice = 150m, SellingPrice = 250m, CurrentStock = 20 };
            context.Products.AddRange(product1, product2);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var expenseRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);
            var reportService = new ReportService(saleRepo, productRepo, expenseRepo, context);

            // Sale 1
            await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer 1",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new CreateSaleItemDto(1, 1, 150m, 0) },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 150m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            ));

            // Sale 2
            await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer 2",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new CreateSaleItemDto(2, 1, 250m, 0) },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 250m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            ));

            // Add 100 Rs adjusted expense
            context.Expenses.Add(new Expense
            {
                Id = 1,
                Description = "Shop Tea / Refreshment",
                Amount = 100m,
                ExpenseDate = DateTime.Today,
                IsAdjusted = true,
                AdjustedFrom = "Today's Sales"
            });
            await context.SaveChangesAsync();

            // 1. Check Dashboard Summary
            var summary = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            Assert.Equal(400m, summary.GrandTotal);          // Gross Sales Revenue
            Assert.Equal(100m, summary.AdjustedExpenses);    // Adjusted Expenses
            Assert.Equal(300m, summary.NetSales);            // Net Sales (After Exp)
            Assert.Equal(150m, summary.RawProfit);           // Gross Margin
            Assert.Equal(50m, summary.NetProfit);            // Clean Net Profit
            Assert.Equal(400m, summary.CashSales);           // Gross Cash Collected
            Assert.Equal(300m, summary.NetCashInDrawer);     // Physical Cash Remaining in Drawer (400 - 100)

            // 2. Check PDF Summary
            var pdfService = new ReportPdfService(context);
            var pdfData = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Admin", new ReportExportOptions());
            Assert.Equal(400m, pdfData.Financials.GrossSales);
            Assert.Equal(150m, pdfData.Financials.RawProfit);
            Assert.Equal(50m, pdfData.Financials.NetProfit);
            Assert.Equal(400m, pdfData.Financials.CashSales);
            Assert.Equal(300m, pdfData.Financials.NetCashInDrawer);
        }
    }
}
