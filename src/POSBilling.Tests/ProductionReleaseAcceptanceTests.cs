using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
using POSBilling.Data.Seed;
using Xunit;
using Xunit.Abstractions;

namespace POSBilling.Tests;

/// <summary>
/// Final Pre-Production Release Acceptance Suite.
/// Tests ACID properties on real file-backed SQLite databases, 12-step full-lifecycle bill editing
/// across all 9 reporting/ledger/inventory modules, and full upgrade + repair + live edit
/// against a cloned copy of the client's actual production backup.
/// </summary>
public class ProductionReleaseAcceptanceTests
{
    private readonly ITestOutputHelper _output;

    public ProductionReleaseAcceptanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static DbContextOptions<POSBillingDbContext> CreateFileDbOptions(string dbPath)
        => new DbContextOptionsBuilder<POSBillingDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

    private static string CreateTempDbPath(string prefix)
    {
        string dir = Path.Combine(Path.GetTempPath(), "POSBilling_ProdAcceptance", $"{prefix}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "POSBilling.db");
    }

    private static void SafeDeleteTempDir(string dbPath)
    {
        try
        {
            SqliteConnection.ClearAllPools();
            var dir = Path.GetDirectoryName(dbPath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
        catch { }
    }

    private static async Task SeedBaseEntitiesAsync(POSBillingDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        db.Users.Add(new User
        {
            Id = 1,
            Username = "owner",
            PasswordHash = "hash",
            FullName = "Shop Owner",
            Role = UserRole.Owner,
            IsActive = true
        });
        db.Categories.Add(new Category { Id = 1, Name = "Sports Gear" });
        db.Salesmen.AddRange(
            new Salesman { Id = 1, Name = "Ali", CommissionRate = 5m, IsActive = true },
            new Salesman { Id = 2, Name = "Usman", CommissionRate = 10m, IsActive = true }
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    /// <summary>
    /// Asserts 100% mathematical synchronization across ALL 9 system modules for a given date.
    /// </summary>
    private async Task AssertFullSystemSynchronizationAsync(
        string dbPath,
        DateTime date,
        decimal expectedGrossSales,
        decimal expectedNetProductRevenue,
        decimal expectedCogs,
        decimal expectedAdjustedExpenses,
        decimal expectedCashSales,
        decimal expectedCardSales,
        decimal expectedPending)
    {
        using var db = new POSBillingDbContext(CreateFileDbOptions(dbPath));
        var saleRepo = new SaleRepository(db);
        var prodRepo = new ProductRepository(db);
        var expRepo = new ExpenseRepository(db);
        var saleService = new SaleService(saleRepo, prodRepo, db);
        var reportService = new ReportService(saleRepo, prodRepo, expRepo, db);
        var pdfService = new ReportPdfService(db);

        var start = date.Date;
        var end = date.Date.AddDays(1).AddTicks(-1);

        decimal expectedRawProfit = expectedNetProductRevenue - expectedCogs;
        decimal expectedNetProfit = expectedRawProfit - expectedAdjustedExpenses;
        decimal expectedNetSales = expectedGrossSales - expectedAdjustedExpenses;
        decimal expectedNetCashInDrawer = expectedCashSales - expectedAdjustedExpenses;

        // 1. ReportService: Visual Dashboard Summary
        var dash = await reportService.GetDashboardSummaryAsync(date, date);
        Assert.Equal(expectedGrossSales, dash.GrandTotal);
        Assert.Equal(expectedAdjustedExpenses, dash.AdjustedExpenses);
        Assert.Equal(expectedNetSales, dash.NetSales);
        Assert.Equal(expectedRawProfit, dash.RawProfit);
        Assert.Equal(expectedNetProfit, dash.NetProfit);
        Assert.Equal(expectedCashSales, dash.CashSales);
        Assert.Equal(expectedCardSales, dash.CardSales);
        Assert.Equal(expectedNetCashInDrawer, dash.NetCashInDrawer);
        Assert.Equal(expectedPending, dash.TotalPendingAmount);

        // 2. ReportService: Daily Sales Grid
        var dailySales = (await reportService.GetDailySalesReportAsync(date, date)).ToList();
        Assert.Equal(expectedGrossSales, dailySales.Sum(x => x.TotalSales));
        Assert.Equal(expectedCashSales, dailySales.Sum(x => x.CashSales));
        Assert.Equal(expectedCardSales, dailySales.Sum(x => x.CardSales));
        Assert.Equal(expectedCashSales + expectedCardSales, dailySales.Sum(x => x.NetAmount));

        // 3. ReportService: Daily Profit Grid
        var dailyProfit = (await reportService.GetDailyProfitReportAsync(date, date)).ToList();
        Assert.Equal(expectedNetProductRevenue, dailyProfit.Sum(x => x.Revenue));
        Assert.Equal(expectedCogs, dailyProfit.Sum(x => x.Cost));
        Assert.Equal(expectedRawProfit, dailyProfit.Sum(x => x.Profit));

        // 4. ReportService: Profit Trend Chart
        var trend = (await reportService.GetProfitTrendAsync(date, date, ReportGroupingType.Daily)).ToList();
        Assert.Equal(expectedRawProfit, trend.Sum(x => x.Profit));

        // 5. ReportService: Total Period Helpers
        Assert.Equal(expectedGrossSales, await reportService.GetTotalSalesForPeriodAsync(date, date));
        Assert.Equal(expectedRawProfit, await reportService.GetTotalProfitForPeriodAsync(date, date));

        // 6. ReportPdfService: Exported PDF Data Aggregate
        var pdf = await pdfService.FetchReportDataAsync(date, date, "QA Auditor");
        Assert.Equal(expectedGrossSales, pdf.Financials.GrossSales);
        Assert.Equal(expectedNetProductRevenue, pdf.Financials.NetSales);
        Assert.Equal(expectedCogs, pdf.Financials.TotalCostOfGoods);
        Assert.Equal(expectedRawProfit, pdf.Financials.RawProfit);
        Assert.Equal(expectedNetProfit, pdf.Financials.NetProfit);
        Assert.Equal(expectedCashSales, pdf.Financials.CashSales);
        Assert.Equal(expectedCardSales, pdf.Financials.CardSales);
        Assert.Equal(expectedNetCashInDrawer, pdf.Financials.NetCashInDrawer);
        Assert.Equal(expectedPending, pdf.Financials.PendingSalesAmount);

        // 7. SaleRepository: Total Sales & Graph Data
        Assert.Equal(expectedGrossSales, await saleRepo.GetTotalSalesAsync(start, end));
        var graph = (await saleRepo.GetSalesGraphDataAsync(start, end)).ToList();
        Assert.Equal(expectedGrossSales, graph.Sum(x => x.Amount));

        // 8. Sales History (GetByDateRangeAsync)
        var history = (await saleService.GetByDateRangeAsync(start, end)).ToList();
        var activeHistory = history.Where(s => s.Status != SaleStatus.Cancelled && s.Status != SaleStatus.Returned).ToList();
        Assert.Equal(expectedGrossSales, activeHistory.Sum(s => s.TotalAmount));
        Assert.Equal(expectedPending, activeHistory.Sum(s => s.PendingAmount));

        // 9. Database Structural Invariants (Payments, Variants, Rounding)
        var allDbSales = await db.Sales.AsNoTracking().Include(s => s.SaleItems).Include(s => s.Payments).ToListAsync();
        foreach (var s in allDbSales)
        {
            if (s.Status == SaleStatus.Cancelled || s.Status == SaleStatus.Returned) continue;

            decimal expectedSub = s.SaleItems.Sum(i => i.TotalPrice);
            Assert.Equal(expectedSub, s.SubTotal);

            decimal expectedTotal = Math.Max(0, Math.Round(s.SubTotal - s.DiscountAmount - s.ReturnAmount + s.TaxAmount + s.PreviousPendingAmount, 0, MidpointRounding.AwayFromZero));
            Assert.Equal(expectedTotal, s.TotalAmount);

            decimal expectedChange = Math.Max(0, s.PaidAmount - s.TotalAmount);
            Assert.Equal(expectedChange, s.ChangeAmount);

            if (s.Payments.Any() || s.Status == SaleStatus.Pending || s.PaymentMethod == PaymentMethod.PayLater)
            {
                decimal effectivePaid = Math.Min(s.PaidAmount, s.TotalAmount);
                Assert.Equal(effectivePaid, s.Payments.Sum(p => p.Amount));
            }
        }

        var variantProducts = await db.Products.AsNoTracking().Include(p => p.ProductVariants).Where(p => p.ProductVariants.Any(v => v.IsActive)).ToListAsync();
        foreach (var vp in variantProducts)
        {
            Assert.Equal(vp.ProductVariants.Where(v => v.IsActive).Sum(v => v.CurrentStock), vp.CurrentStock);
        }
    }

    // =========================================================================
    // TEST 1: FULL ACID PROPERTIES ON PHYSICAL SQLITE FILE
    // =========================================================================
    [Fact]
    public async Task ACID_AtomicityConsistencyIsolationDurability_VerifiedOnRealSqliteFile()
    {
        string dbPath = CreateTempDbPath("ACID");
        try
        {
            // Setup initial schema & catalog
            int p1Id, p2Id, v1Id;
            using (var setupDb = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                await SeedBaseEntitiesAsync(setupDb);
                var p1 = new Product { Name = "Cricket Bat", CategoryId = 1, PurchasePrice = 1500m, SellingPrice = 2500m, CurrentStock = 10, Unit = "Pcs", IsActive = true };
                var p2 = new Product { Name = "Gym Rod", CategoryId = 1, PurchasePrice = 500m, SellingPrice = 900m, CurrentStock = 3, Unit = "Pcs", IsActive = true };
                setupDb.Products.AddRange(p1, p2);
                await setupDb.SaveChangesAsync();

                var v1 = new ProductVariant { ProductId = p2.Id, Size = "4ft", Color = "Silver", PurchasePrice = 600m, AdditionalPrice = 100m, CurrentStock = 3, IsActive = true };
                setupDb.ProductVariants.Add(v1);
                await setupDb.SaveChangesAsync();

                p1Id = p1.Id; p2Id = p2.Id; v1Id = v1.Id;
            }

            // 1A. ATOMICITY on CreateSaleAsync: item 1 valid, item 2 exceeds stock -> 0 records written!
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                await Assert.ThrowsAsync<InvalidOperationException>(() => svc.CreateSaleAsync(new CreateSaleDto(
                    CustomerId: null, CustomerName: "Rollback Customer", CustomerPhone: "03000001111",
                    UserId: 1, SalesmanId: 1,
                    Items: new List<CreateSaleItemDto>
                    {
                        new(p1Id, 4, 2500m, 0),
                        new(p2Id, 5, 1000m, 0, ProductVariantId: v1Id) // only 3 in stock!
                    },
                    DiscountAmount: 0, TaxPercent: 0, PaidAmount: 15000m,
                    PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    Notes: null, HasReceipt: true)));
            }

            // Verify with fresh connection: 0 sales, 0 customers, 0 inventory movements, stock unchanged
            using (var verifyDb = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                Assert.Equal(0, await verifyDb.Sales.CountAsync());
                Assert.Equal(0, await verifyDb.Customers.CountAsync());
                Assert.Equal(0, await verifyDb.Inventories.CountAsync());
                Assert.Equal(10, (await verifyDb.Products.FirstAsync(p => p.Id == p1Id)).CurrentStock);
                Assert.Equal(3, (await verifyDb.ProductVariants.FirstAsync(v => v.Id == v1Id)).CurrentStock);
            }

            // Create valid sale: 2x Bat (2500) + 1x Rod 4ft (1000) = 6000
            int saleId, item1Id, item2Id;
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                var s = await svc.CreateSaleAsync(new CreateSaleDto(
                    CustomerId: null, CustomerName: "Kamran", CustomerPhone: "03001231234",
                    UserId: 1, SalesmanId: 1,
                    Items: new List<CreateSaleItemDto>
                    {
                        new(p1Id, 2, 2500m, 0),
                        new(p2Id, 1, 1000m, 0, ProductVariantId: v1Id, SelectedSize: "4ft", SelectedColor: "Silver")
                    },
                    DiscountAmount: 0, TaxPercent: 0, PaidAmount: 6000m,
                    PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    Notes: null, HasReceipt: true));
                saleId = s.Id;
                item1Id = s.Items.First(i => i.ProductId == p1Id).Id;
                item2Id = s.Items.First(i => i.ProductId == p2Id).Id;
            }
            // Stock now: p1 = 8, v1 = 2 (p2 = 2)

            // 1B. ATOMICITY on UpdateSaleAsync: fail on purchase price floor violation AFTER mutating item 1 & removing item 2
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                await Assert.ThrowsAsync<InvalidOperationException>(() => svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: saleId, CustomerName: "FakeName", CustomerPhone: "03999999999",
                    SalesmanId: 2, PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.Online,
                    DiscountAmount: 0, TaxPercent: 0, PaidAmount: 0m,
                    Items: new List<UpdateSaleItemDto>
                    {
                        new(item1Id, 5, 1400m, 0, ProductId: p1Id, ProductName: "Cricket Bat") // 1400 < purchase price 1500!
                    })));
            }

            // 1C. ISOLATION: Another connection sells remaining 2 units of v1 before an edit tries to add 1 more unit
            using (var dbOther = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svcOther = new SaleService(new SaleRepository(dbOther), new ProductRepository(dbOther), dbOther);
                await svcOther.CreateSaleAsync(new CreateSaleDto(
                    CustomerId: null, CustomerName: "Other Buyer", CustomerPhone: "03110000000",
                    UserId: 1, SalesmanId: 2,
                    Items: new List<CreateSaleItemDto> { new(p2Id, 2, 1000m, 0, ProductVariantId: v1Id, SelectedSize: "4ft", SelectedColor: "Silver") },
                    DiscountAmount: 0, TaxPercent: 0, PaidAmount: 2000m,
                    PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    Notes: null, HasReceipt: true));
            }
            // v1 stock is now 0! Attempting to increase item2 qty from 1 -> 2 MUST be rejected!
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                await Assert.ThrowsAsync<InvalidOperationException>(() => svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: saleId, CustomerName: "Kamran", CustomerPhone: "03001231234",
                    SalesmanId: 1, PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    DiscountAmount: 0, TaxPercent: 0, PaidAmount: 7000m,
                    Items: new List<UpdateSaleItemDto>
                    {
                        new(item1Id, 2, 2500m, 0, ProductId: p1Id, ProductName: "Cricket Bat"),
                        new(item2Id, 2, 1000m, 0, ProductId: p2Id, ProductVariantId: v1Id, ProductName: "Gym Rod")
                    })));
            }

            // 1D. DURABILITY: Perform valid edit, clear ALL SQLite connection pools, reopen fresh file, assert exact state
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                await svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: saleId, CustomerName: "Kamran", CustomerPhone: "03001231234",
                    SalesmanId: 2, PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.PhoneOrder,
                    DiscountAmount: 200m, TaxPercent: 0, PaidAmount: 3000m,
                    Items: new List<UpdateSaleItemDto>
                    {
                        new(item1Id, 3, 2600m, 0, ProductId: p1Id, ProductName: "Cricket Bat"),
                        new(item2Id, 1, 1000m, 0, ProductId: p2Id, ProductVariantId: v1Id, ProductName: "Gym Rod")
                    },
                    ReturnAmount: 100m,
                    PreviousPendingAmount: 500m));
            }

            SqliteConnection.ClearAllPools();

            using (var reopenedDb = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var sale = await reopenedDb.Sales.AsNoTracking().Include(s => s.SaleItems).Include(s => s.Payments).FirstAsync(s => s.Id == saleId);
                // SubTotal = 3*2600 + 1*1000 = 8800; Discount=200; Return=100; PrevPending=500 => Total = 9000; Paid=3000 => Pending=6000
                Assert.Equal(8800m, sale.SubTotal);
                Assert.Equal(9000m, sale.TotalAmount);
                Assert.Equal(3000m, sale.PaidAmount);
                Assert.Equal(SaleStatus.Pending, sale.Status);
                Assert.Equal(2, sale.SalesmanId);
                Assert.Single(sale.Payments);
                Assert.Equal(3000m, sale.Payments.Sum(p => p.Amount));

                Assert.Equal(7, (await reopenedDb.Products.AsNoTracking().FirstAsync(p => p.Id == p1Id)).CurrentStock);
                Assert.Equal(0, (await reopenedDb.ProductVariants.AsNoTracking().FirstAsync(v => v.Id == v1Id)).CurrentStock);
            }

            // Verify entire system sync (Sale 1: Total 9000, NetRev 8500, COGS 3*1500+1*600=5100, Cash 3000, Pending 6000
            //                         + Sale 2: Total 2000, NetRev 2000, COGS 2*600=1200, Cash 2000, Pending 0)
            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 11000m,
                expectedNetProductRevenue: 10500m,
                expectedCogs: 6300m,
                expectedAdjustedExpenses: 0m,
                expectedCashSales: 5000m,
                expectedCardSales: 0m,
                expectedPending: 6000m);

            _output.WriteLine("ACID (Atomicity, Consistency, Isolation, Durability) PASSED 100% on real SQLite file.");
        }
        finally
        {
            SafeDeleteTempDir(dbPath);
        }
    }

    // =========================================================================
    // TEST 2: 12-STEP FULL BILL EDIT LIFECYCLE PROPAGATION TEST
    // =========================================================================
    [Fact]
    public async Task FullLifecycle_EveryPossibleBillEdit_PropagatesAccuratelyAcrossAllModules()
    {
        string dbPath = CreateTempDbPath("Lifecycle12Step");
        try
        {
            int pStdId, pVarId, vSmallId, vLargeId, pKgId;
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                await SeedBaseEntitiesAsync(db);

                var pStd = new Product { Name = "Tape Ball", CategoryId = 1, PurchasePrice = 100m, SellingPrice = 200m, CurrentStock = 20, Unit = "Pcs", IsActive = true };
                var pVar = new Product { Name = "Jersey", CategoryId = 1, PurchasePrice = 500m, SellingPrice = 1000m, CurrentStock = 10, Unit = "Pcs", IsActive = true };
                var pKg = new Product { Name = "Iron Weight", CategoryId = 1, PurchasePrice = 200m, SellingPrice = 400m, CurrentStock = 15, Unit = "Kg", IsActive = true };
                db.Products.AddRange(pStd, pVar, pKg);
                await db.SaveChangesAsync();

                var vSmall = new ProductVariant { ProductId = pVar.Id, Size = "M", Color = "Blue", PurchasePrice = 550m, AdditionalPrice = 0m, CurrentStock = 6, IsActive = true };
                var vLarge = new ProductVariant { ProductId = pVar.Id, Size = "XL", Color = "Red", PurchasePrice = 650m, AdditionalPrice = 200m, CurrentStock = 4, IsActive = true };
                db.ProductVariants.AddRange(vSmall, vLarge);

                // Expenses: 1 Adjusted (500) + 1 Unadjusted/Pending (300)
                db.Expenses.AddRange(
                    new Expense { Description = "Shop Tea & Lunch", Amount = 500m, ExpenseDate = DateTime.Today, IsAdjusted = true },
                    new Expense { Description = "Electricity Bill", Amount = 300m, ExpenseDate = DateTime.Today, IsAdjusted = false }
                );
                await db.SaveChangesAsync();

                pStdId = pStd.Id; pVarId = pVar.Id; vSmallId = vSmall.Id; vLargeId = vLarge.Id; pKgId = pKg.Id;
            }

            // STEP 1: Create Cash Sale with Change Given (Paid 5000 for 3000 bill => Change 2000)
            // Items: 5x Tape Ball (Sell 200, Cost 100) + 2x Jersey M (Sell 1000, Cost 550) = SubTotal 3000, COGS = 500 + 1100 = 1600
            SaleDto sale;
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                sale = await svc.CreateSaleAsync(new CreateSaleDto(
                    CustomerId: null, CustomerName: "Customer A", CustomerPhone: "03001111111",
                    UserId: 1, SalesmanId: 1,
                    Items: new List<CreateSaleItemDto>
                    {
                        new(pStdId, 5, 200m, 0),
                        new(pVarId, 2, 1000m, 0, ProductVariantId: vSmallId, SelectedSize: "M", SelectedColor: "Blue")
                    },
                    DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 5000m,
                    PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    Notes: null, HasReceipt: true));
            }
            int custAId = sale.CustomerId!.Value;

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 3000m, expectedNetProductRevenue: 3000m, expectedCogs: 1600m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 3000m, expectedCardSales: 0m, expectedPending: 0m);

            // STEP 2 & 3: Edit Bill -> Decrease Tape Ball 5->2, Remove Jersey M, Add Jersey XL (2x @1200, Cost 650) + Add Outsource (1x @2000, Unsettled Cost 0)
            // SubTotal = 2*200 (400) + 2*1200 (2400) + 1*2000 (2000) = 4800
            // COGS = 2*100 (200) + 2*650 (1300) + 0 = 1500
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                var stdItem = sale.Items.First(i => i.ProductId == pStdId);
                sale = await svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: sale.Id, CustomerName: "Customer A", CustomerPhone: "03001111111",
                    SalesmanId: 1, PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 4800m,
                    Items: new List<UpdateSaleItemDto>
                    {
                        new(stdItem.Id, 2, 200m, 0, ProductId: pStdId, ProductName: "Tape Ball"),
                        new(0, 2, 1200m, 0, ProductId: pVarId, ProductVariantId: vLargeId, ProductName: "Jersey XL", SelectedSize: "XL", SelectedColor: "Red"),
                        new(0, 1, 2000m, 0, UnitCost: 0m, OutsourceSupplier: "Sialkot Sports", IsCostSettled: false, IsOutsourced: true, OutsourceItemName: "Custom Kit")
                    }));
                Assert.True(sale.IsOutsourced);
                Assert.True(sale.HasPendingOutsourceCost);
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 4800m, expectedNetProductRevenue: 4800m, expectedCogs: 1500m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 4800m, expectedCardSales: 0m, expectedPending: 0m);

            // STEP 4 & 5: Edit Discount (300), ReturnAmount (200), Tax (10% of 4800 = 480), PreviousPending (720) + Change Salesman (1->2) & Customer (A->B)
            // TotalAmount = 4800 - 300 - 200 + 480 + 720 = 5500
            // NetProductRevenue = 4800 - 300 - 200 = 4300; COGS = 1500 => RawProfit = 2800
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                sale = await svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: sale.Id, CustomerName: "Customer B", CustomerPhone: "03002222222",
                    SalesmanId: 2, PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    DiscountAmount: 300m, TaxPercent: 10m, PaidAmount: 5500m,
                    Items: sale.Items.Select(i => new UpdateSaleItemDto(
                        i.Id, i.Quantity, i.UnitPrice, i.DiscountPercent, i.CustomPrices,
                        i.UnitCost, i.OutsourceSupplier, i.IsCostSettled, i.ProductId, i.ProductVariantId,
                        i.ProductName, i.SelectedSize, i.SelectedColor, i.IsOutsourced, i.OutsourceItemName)).ToList(),
                    ReturnAmount: 200m,
                    PreviousPendingAmount: 720m));
            }
            int custBId = sale.CustomerId!.Value;
            Assert.NotEqual(custAId, custBId);
            Assert.Equal(5500m, sale.TotalAmount);

            // Verify Customer A ledger now has 0 invoices & 0 balance, Customer B has 5500 debit & 5500 credit (0 balance)
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var custSvc = new CustomerService(db);
                var ledgerA = await custSvc.GetCustomerLedgerAsync(custAId);
                var ledgerB = await custSvc.GetCustomerLedgerAsync(custBId);
                Assert.Equal(0, ledgerA!.Summary.TotalInvoicesCount);
                Assert.Equal(0m, ledgerA.Summary.CurrentBalance);
                Assert.Equal(1, ledgerB!.Summary.TotalInvoicesCount);
                Assert.Equal(5500m, ledgerB.Summary.TotalDebit);
                Assert.Equal(5500m, ledgerB.Summary.TotalCredit);
                Assert.Equal(0m, ledgerB.Summary.CurrentBalance);
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 5500m, expectedNetProductRevenue: 4300m, expectedCogs: 1500m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 5500m, expectedCardSales: 0m, expectedPending: 0m);

            // STEP 6: Switch to PayLater with partial payment PKR 2,000 -> Pending = 3,500
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                sale = await svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: sale.Id, CustomerName: "Customer B", CustomerPhone: "03002222222",
                    SalesmanId: 2, PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.WalkIn,
                    DiscountAmount: 300m, TaxPercent: 10m, PaidAmount: 2000m,
                    Items: sale.Items.Select(i => new UpdateSaleItemDto(
                        i.Id, i.Quantity, i.UnitPrice, i.DiscountPercent, i.CustomPrices,
                        i.UnitCost, i.OutsourceSupplier, i.IsCostSettled, i.ProductId, i.ProductVariantId,
                        i.ProductName, i.SelectedSize, i.SelectedColor, i.IsOutsourced, i.OutsourceItemName)).ToList(),
                    ReturnAmount: 200m,
                    PreviousPendingAmount: 720m));
                Assert.Equal(SaleStatus.Pending, sale.Status);
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 5500m, expectedNetProductRevenue: 4300m, expectedCogs: 1500m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 2000m, expectedCardSales: 0m, expectedPending: 3500m);

            // STEP 7: Partial Settlement of PKR 1,500 via Card -> Cash = 2000, Card = 1500, Pending = 2000
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                Assert.True(await svc.SettlePendingSaleAsync(sale.Id, PaymentMethod.Card, 1500m));
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 5500m, expectedNetProductRevenue: 4300m, expectedCogs: 1500m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 2000m, expectedCardSales: 1500m, expectedPending: 2000m);

            // STEP 8: Edit bill -> reduce PaidAmount from 3500 to 2500 (trims 1000 off newest Card payment => Cash=2000, Card=500, Pending=3000)
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                sale = await svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: sale.Id, CustomerName: "Customer B", CustomerPhone: "03002222222",
                    SalesmanId: 2, PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.WalkIn,
                    DiscountAmount: 300m, TaxPercent: 10m, PaidAmount: 2500m,
                    Items: sale.Items.Select(i => new UpdateSaleItemDto(
                        i.Id, i.Quantity, i.UnitPrice, i.DiscountPercent, i.CustomPrices,
                        i.UnitCost, i.OutsourceSupplier, i.IsCostSettled, i.ProductId, i.ProductVariantId,
                        i.ProductName, i.SelectedSize, i.SelectedColor, i.IsOutsourced, i.OutsourceItemName)).ToList(),
                    ReturnAmount: 200m,
                    PreviousPendingAmount: 720m));
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 5500m, expectedNetProductRevenue: 4300m, expectedCogs: 1500m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 2000m, expectedCardSales: 500m, expectedPending: 3000m);

            // STEP 9: Edit bill -> switch to Card & PaidAmount 5500 (adds 3000 Card adjustment => Cash=2000, Card=3500, Pending=0, Status=Completed)
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                sale = await svc.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: sale.Id, CustomerName: "Customer B", CustomerPhone: "03002222222",
                    SalesmanId: 2, PaymentMethod: PaymentMethod.Card, OrderType: OrderType.WalkIn,
                    DiscountAmount: 300m, TaxPercent: 10m, PaidAmount: 5500m,
                    Items: sale.Items.Select(i => new UpdateSaleItemDto(
                        i.Id, i.Quantity, i.UnitPrice, i.DiscountPercent, i.CustomPrices,
                        i.UnitCost, i.OutsourceSupplier, i.IsCostSettled, i.ProductId, i.ProductVariantId,
                        i.ProductName, i.SelectedSize, i.SelectedColor, i.IsOutsourced, i.OutsourceItemName)).ToList(),
                    ReturnAmount: 200m,
                    PreviousPendingAmount: 720m));
                Assert.Equal(SaleStatus.Completed, sale.Status);
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 5500m, expectedNetProductRevenue: 4300m, expectedCogs: 1500m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 2000m, expectedCardSales: 3500m, expectedPending: 0m);

            // STEP 10: Settle Outsource Cost (1200) -> COGS rises 1500 -> 2700, RawProfit drops 2800 -> 1600, NetProfit = 1100
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                var outItem = sale.Items.First(i => i.IsOutsourced);
                Assert.True(await svc.SettleOutsourceCostAsync(sale.Id, outItem.Id, 1200m, "Sialkot Sports"));
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 5500m, expectedNetProductRevenue: 4300m, expectedCogs: 2700m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 2000m, expectedCardSales: 3500m, expectedPending: 0m);

            // STEP 11: Create & Return a second sale (with Kg product) -> must leave all metrics untouched & restore stock!
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);
                var s2 = await svc.CreateSaleAsync(new CreateSaleDto(
                    CustomerId: null, CustomerName: "Returner", CustomerPhone: "03003333333",
                    UserId: 1, SalesmanId: 1,
                    Items: new List<CreateSaleItemDto> { new(pKgId, 3, 400m, 0) },
                    DiscountAmount: 0, TaxPercent: 0, PaidAmount: 1200m,
                    PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                    Notes: null, HasReceipt: true));
                Assert.True(await svc.ReturnSaleAsync(s2.Id));
            }

            await AssertFullSystemSynchronizationAsync(
                dbPath, DateTime.Today,
                expectedGrossSales: 5500m, expectedNetProductRevenue: 4300m, expectedCogs: 2700m,
                expectedAdjustedExpenses: 500m, expectedCashSales: 2000m, expectedCardSales: 3500m, expectedPending: 0m);

            // STEP 12: Inventory Ledger Exact Stock Reconciliation for EVERY Product!
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var initialStocks = new Dictionary<int, int> { [pStdId] = 20, [pVarId] = 10, [pKgId] = 15 };
                var expectedFinalStocks = new Dictionary<int, int> { [pStdId] = 18, [pVarId] = 8, [pKgId] = 15 };

                foreach (var kv in initialStocks)
                {
                    var prod = await db.Products.AsNoTracking().FirstAsync(p => p.Id == kv.Key);
                    var movements = await db.Inventories.AsNoTracking().Where(i => i.ProductId == kv.Key).ToListAsync();
                    int netIn = movements.Where(m => m.MovementType == StockMovementType.StockIn || m.MovementType == StockMovementType.SaleReturn).Sum(m => m.Quantity);
                    int netOut = movements.Where(m => m.MovementType == StockMovementType.StockOut).Sum(m => m.Quantity);
                    Assert.Equal(expectedFinalStocks[kv.Key], prod.CurrentStock);
                    Assert.Equal(kv.Value + netIn - netOut, prod.CurrentStock);
                }
            }

            _output.WriteLine("12-Step Full Bill Edit Lifecycle PASSED 100% across all 9 modules and Inventory Ledger.");
        }
        finally
        {
            SafeDeleteTempDir(dbPath);
        }
    }

    // =========================================================================
    // TEST 3: REAL CLIENT PRODUCTION BACKUP UPGRADE, SELF-HEAL & LIVE EDIT TEST
    // =========================================================================
    [Fact]
    public async Task ClientBackup_UpgradeAutoRepair_AndLiveReceiptEdit_EndToEndVerification()
    {
        string clientBackupPath = @"c:\Users\QS\Downloads\Client Projects\POS-Sport\TEST\ZS-POS_Manual_20261122_200807.posbak";
        if (!File.Exists(clientBackupPath))
        {
            _output.WriteLine("Skipped: client backup file not present at TEST/ZS-POS_Manual_20261122_200807.posbak");
            return;
        }

        string dbPath = CreateTempDbPath("ClientUpgrade");
        try
        {
            // 1. Extract untouched client .posbak into isolated temp DB
            using (var archive = ZipFile.OpenRead(clientBackupPath))
            {
                var dbEntry = archive.Entries.FirstOrDefault(e => e.Name.EndsWith(".db", StringComparison.OrdinalIgnoreCase));
                Assert.NotNull(dbEntry);
                dbEntry!.ExtractToFile(dbPath, overwrite: true);
            }

            // 2. Run EXACT Program.cs startup upgrade + self-healing pipeline
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                await DbSeeder.SeedAsync(db);
                var costReport = await DatabaseRepairService.RepairHistoricalCorruptedCostsAsync(db);
                Assert.True(costReport.Success);
                int paymentsHealed = await DatabaseRepairService.RepairPaymentSynchronizationAsync(db);
                _output.WriteLine($"Client DB Auto-Upgrade: Repaired {costReport.RepairedCount} corrupted item costs (restored PKR {costReport.TotalCostDifferenceRepaired:N2}) & healed {paymentsHealed} payment-desynced sales.");
                Assert.True(paymentsHealed > 0); // Must heal the 37+ legacy desynced sales!
            }

            // 3. Verify idempotency (2nd startup makes 0 changes)
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var secondCost = await DatabaseRepairService.RepairHistoricalCorruptedCostsAsync(db);
                int secondPay = await DatabaseRepairService.RepairPaymentSynchronizationAsync(db);
                Assert.Equal(0, secondCost.RepairedCount);
                Assert.Equal(0, secondPay);
            }

            // 4. Verify ZERO payment desyncs remain across ALL ~2,700 sales in the entire database!
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var salesWithPayments = await db.Sales.AsNoTracking().Include(s => s.Payments).Where(s => s.Payments.Any()).ToListAsync();
                foreach (var s in salesWithPayments)
                {
                    Assert.NotEqual(SaleStatus.Cancelled, s.Status);
                    Assert.NotEqual(SaleStatus.Returned, s.Status);
                    decimal effectivePaid = Math.Min(Math.Max(0m, s.PaidAmount), Math.Max(0m, s.TotalAmount));
                    Assert.InRange(Math.Abs(effectivePaid - s.Payments.Sum(p => p.Amount)), 0m, 0.01m);
                }
                _output.WriteLine($"Verified all {salesWithPayments.Count} sales with payment records have 0.00 PKR discrepancy.");
            }

            // 5. Verify 100% cross-screen synchronization across ALL November dates on the upgraded client DB!
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var saleRepo = new SaleRepository(db);
                var prodRepo = new ProductRepository(db);
                var expRepo = new ExpenseRepository(db);
                var reportService = new ReportService(saleRepo, prodRepo, expRepo, db);
                var pdfService = new ReportPdfService(db);

                for (int day = 12; day <= 22; day++)
                {
                    var d = new DateTime(2026, 11, day);
                    var dash = await reportService.GetDashboardSummaryAsync(d, d);
                    var gridSales = (await reportService.GetDailySalesReportAsync(d, d)).ToList();
                    var gridProfit = (await reportService.GetDailyProfitReportAsync(d, d)).ToList();
                    var trend = (await reportService.GetProfitTrendAsync(d, d, ReportGroupingType.Daily)).ToList();
                    var pdf = await pdfService.FetchReportDataAsync(d, d, "Audit");
                    var repoSales = await saleRepo.GetTotalSalesAsync(d, d.AddDays(1).AddTicks(-1));

                    Assert.Equal(dash.GrandTotal, gridSales.Sum(x => x.TotalSales));
                    Assert.Equal(dash.GrandTotal, pdf.Financials.GrossSales);
                    Assert.Equal(dash.GrandTotal, repoSales);
                    Assert.Equal(dash.RawProfit, gridProfit.Sum(x => x.Profit));
                    Assert.Equal(dash.RawProfit, trend.Sum(x => x.Profit));
                    Assert.Equal(dash.RawProfit, pdf.Financials.RawProfit);
                    Assert.Equal(dash.NetProfit, pdf.Financials.NetProfit);
                    Assert.Equal(dash.CashSales, gridSales.Sum(x => x.CashSales));
                    Assert.Equal(dash.CashSales, pdf.Financials.CashSales);
                    Assert.Equal(dash.CardSales, gridSales.Sum(x => x.CardSales));
                    Assert.Equal(dash.CardSales, pdf.Financials.CardSales);
                    Assert.Equal(dash.TotalPendingAmount, pdf.Financials.PendingSalesAmount);

                    if (dash.GrandTotal > 0)
                    {
                        Assert.True(dash.RawProfit >= 0, $"Expected non-negative gross margin on {d:yyyy-MM-dd}, got {dash.RawProfit}");
                    }
                }
            }

            // 6. Live Receipt Edit on a Real Client Invoice (Nov 22) -> Verify delta propagates identically everywhere!
            var targetDate = new DateTime(2026, 11, 22);
            DashboardSummaryDto beforeDash;
            SaleDto targetSale;

            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var saleRepo = new SaleRepository(db);
                var prodRepo = new ProductRepository(db);
                var expRepo = new ExpenseRepository(db);
                var reportService = new ReportService(saleRepo, prodRepo, expRepo, db);
                var saleService = new SaleService(saleRepo, prodRepo, db);

                beforeDash = await reportService.GetDashboardSummaryAsync(targetDate, targetDate);

                // Pick a completed cash invoice on Nov 22 with at least 1 item
                var nov22Sales = (await saleService.GetByDateRangeAsync(targetDate, targetDate.AddDays(1).AddTicks(-1))).ToList();
                targetSale = nov22Sales.First(s => s.Status == SaleStatus.Completed && s.PaymentMethod == PaymentMethod.Cash && s.Items.Any());

                // Edit: add PKR 500 to DiscountAmount and add PKR 500 to PreviousPendingAmount (keeps TotalAmount same, drops NetProductRevenue & RawProfit by 500),
                // AND reduce PaidAmount by 1,000 so Status becomes Pending with PKR 1,000 due!
                decimal newDiscount = targetSale.DiscountAmount + 500m;
                decimal newPrevPending = targetSale.PreviousPendingAmount + 500m;
                decimal newPaid = Math.Max(0, targetSale.TotalAmount - 1000m);

                var edited = await saleService.UpdateSaleAsync(new UpdateSaleDto(
                    SaleId: targetSale.Id,
                    CustomerName: targetSale.CustomerName ?? "Walk-in",
                    CustomerPhone: targetSale.CustomerPhone ?? "",
                    SalesmanId: targetSale.SalesmanId,
                    PaymentMethod: PaymentMethod.PayLater,
                    OrderType: targetSale.OrderType,
                    DiscountAmount: newDiscount,
                    TaxPercent: targetSale.TaxPercent,
                    PaidAmount: newPaid,
                    Items: targetSale.Items.Select(i => new UpdateSaleItemDto(
                        i.Id, i.Quantity, i.UnitPrice, i.DiscountPercent, i.CustomPrices,
                        i.UnitCost, i.OutsourceSupplier, i.IsCostSettled, i.ProductId, i.ProductVariantId,
                        i.ProductName, i.SelectedSize, i.SelectedColor, i.IsOutsourced, i.OutsourceItemName)).ToList(),
                    ReturnAmount: targetSale.ReturnAmount,
                    PreviousPendingAmount: newPrevPending));

                Assert.Equal(SaleStatus.Pending, edited.Status);
                Assert.Equal(1000m, edited.PendingAmount);
            }

            // Re-verify ALL reporting surfaces on Nov 22 reflect the exact delta (-500 profit, -1000 cash, +1000 pending)
            using (var db = new POSBillingDbContext(CreateFileDbOptions(dbPath)))
            {
                var saleRepo = new SaleRepository(db);
                var prodRepo = new ProductRepository(db);
                var expRepo = new ExpenseRepository(db);
                var reportService = new ReportService(saleRepo, prodRepo, expRepo, db);
                var pdfService = new ReportPdfService(db);

                var afterDash = await reportService.GetDashboardSummaryAsync(targetDate, targetDate);
                var afterGridSales = (await reportService.GetDailySalesReportAsync(targetDate, targetDate)).ToList();
                var afterGridProfit = (await reportService.GetDailyProfitReportAsync(targetDate, targetDate)).ToList();
                var afterPdf = await pdfService.FetchReportDataAsync(targetDate, targetDate, "Audit");

                Assert.Equal(beforeDash.RawProfit - 500m, afterDash.RawProfit);
                Assert.Equal(beforeDash.CashSales - 1000m, afterDash.CashSales);
                Assert.Equal(beforeDash.TotalPendingAmount + 1000m, afterDash.TotalPendingAmount);

                // Still 100% synchronized across Dash, Grid, and PDF!
                Assert.Equal(afterDash.GrandTotal, afterGridSales.Sum(x => x.TotalSales));
                Assert.Equal(afterDash.GrandTotal, afterPdf.Financials.GrossSales);
                Assert.Equal(afterDash.RawProfit, afterGridProfit.Sum(x => x.Profit));
                Assert.Equal(afterDash.RawProfit, afterPdf.Financials.RawProfit);
                Assert.Equal(afterDash.CashSales, afterGridSales.Sum(x => x.CashSales));
                Assert.Equal(afterDash.CashSales, afterPdf.Financials.CashSales);
                Assert.Equal(afterDash.TotalPendingAmount, afterPdf.Financials.PendingSalesAmount);
            }

            _output.WriteLine("Real Client Backup Upgrade + Self-Heal + Live Bill Edit PASSED 100%!");
        }
        finally
        {
            SafeDeleteTempDir(dbPath);
        }
    }

    // =========================================================================
    // TEST 4: GENERATE READY-TO-IMPORT MANUAL QA TEST DATABASE (.posbak + .db)
    // =========================================================================
    [Fact]
    public async Task Generate_ManualQA_TestDatabase_AndVerifyExpectedTotals()
    {
        string testDir = @"c:\Users\QS\Downloads\Client Projects\POS-Sport\TEST";
        Directory.CreateDirectory(testDir);
        string qaDbPath = Path.Combine(testDir, "QA_Verification_Test.db");
        string qaBakPath = Path.Combine(testDir, "QA_Verification_Test.posbak");

        SqliteConnection.ClearAllPools();
        if (File.Exists(qaDbPath)) File.Delete(qaDbPath);
        if (File.Exists(qaDbPath + "-wal")) File.Delete(qaDbPath + "-wal");
        if (File.Exists(qaDbPath + "-shm")) File.Delete(qaDbPath + "-shm");
        if (File.Exists(qaBakPath)) File.Delete(qaBakPath);

        int batId, dumbbellId, v2kgId, v5kgId, ropeId, adminUserId, smAliId, smUsmanId;

        using (var db = new POSBillingDbContext(CreateFileDbOptions(qaDbPath)))
        {
            await DbSeeder.SeedAsync(db);

            var admin = await db.Users.FirstAsync();
            adminUserId = admin.Id;
            var cat = await db.Categories.FirstAsync();

            var smAli = new Salesman { Name = "Ali (QA)", CommissionRate = 5m, IsActive = true };
            var smUsman = new Salesman { Name = "Usman (QA)", CommissionRate = 10m, IsActive = true };
            db.Salesmen.AddRange(smAli, smUsman);

            var bat = new Product { Name = "QA Cricket Bat", CategoryId = cat.Id, PurchasePrice = 1000m, SellingPrice = 1500m, CurrentStock = 20, MinimumStock = 3, Unit = "Pcs", IsActive = true };
            var dumbbell = new Product { Name = "QA Dumbbell Set", CategoryId = cat.Id, PurchasePrice = 500m, SellingPrice = 800m, CurrentStock = 20, MinimumStock = 4, Unit = "Pcs", IsActive = true };
            var rope = new Product { Name = "QA Gym Rope", CategoryId = cat.Id, PurchasePrice = 100m, SellingPrice = 200m, CurrentStock = 50, MinimumStock = 5, Unit = "Ft", IsActive = true };
            db.Products.AddRange(bat, dumbbell, rope);
            await db.SaveChangesAsync();

            var v2kg = new ProductVariant { ProductId = dumbbell.Id, Size = "2kg", Color = "Black", PurchasePrice = 600m, AdditionalPrice = 200m, CurrentStock = 10, MinimumStock = 2, IsActive = true };
            var v5kg = new ProductVariant { ProductId = dumbbell.Id, Size = "5kg", Color = "Black", PurchasePrice = 1200m, AdditionalPrice = 700m, CurrentStock = 10, MinimumStock = 2, IsActive = true };
            db.ProductVariants.AddRange(v2kg, v5kg);

            db.Expenses.AddRange(
                new Expense { Description = "QA Tea & Snacks (Adjusted)", Category = "Shop", Amount = 500m, ExpenseDate = DateTime.Today, IsAdjusted = true, AdjustedFrom = "Today's Sales" },
                new Expense { Description = "QA Electricity Bill (Pending)", Category = "Utilities", Amount = 1000m, ExpenseDate = DateTime.Today, IsAdjusted = false }
            );
            await db.SaveChangesAsync();

            batId = bat.Id; dumbbellId = dumbbell.Id; v2kgId = v2kg.Id; v5kgId = v5kg.Id; ropeId = rope.Id;
            smAliId = smAli.Id; smUsmanId = smUsman.Id;
        }

        using (var db = new POSBillingDbContext(CreateFileDbOptions(qaDbPath)))
        {
            var svc = new SaleService(new SaleRepository(db), new ProductRepository(db), db);

            // Bill 1: Cash + Change Given (Bill = 3000, Paid = 5000, Change = 2000, COGS = 2000, Profit = 1000)
            await svc.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "QA Cash Customer", CustomerPhone: "03001000001",
                UserId: adminUserId, SalesmanId: smAliId,
                Items: new List<CreateSaleItemDto> { new(batId, 2, 1500m, 0) },
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 5000m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                Notes: "QA Bill 1 - Cash with PKR 2,000 change", HasReceipt: true));

            // Bill 2: Card/EasyPaisa + Variant + Discount (SubTotal 3000 - Disc 200 = 2800, COGS = 2400, Profit = 400)
            await svc.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "QA Online Customer", CustomerPhone: "03001000002",
                UserId: adminUserId, SalesmanId: smUsmanId,
                Items: new List<CreateSaleItemDto> { new(dumbbellId, 2, 1500m, 0, ProductVariantId: v5kgId, SelectedSize: "5kg", SelectedColor: "Black") },
                DiscountAmount: 200m, TaxPercent: 0m, PaidAmount: 2800m,
                PaymentMethod: PaymentMethod.Card, OrderType: OrderType.Online,
                Notes: "Online: EasyPaisa | QA Bill 2", HasReceipt: true));

            // Bill 3: PayLater Pending + Outsource + Previous Pending + Partial Cash & Card Settlement
            // SubTotal = 1500 + 2500 = 4000, PrevPending = 500 => Total = 4500, COGS = 1000 + 1500 = 2500, Profit = 1500
            // Down Payment = 1500 (Cash), Settlement = 1000 (Card) => Paid = 2500, Pending = 2000
            var bill3 = await svc.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "QA Pending Customer", CustomerPhone: "03001000003",
                UserId: adminUserId, SalesmanId: smAliId,
                Items: new List<CreateSaleItemDto>
                {
                    new(batId, 1, 1500m, 0),
                    new(null, 1, 2500m, 0, IsOutsourced: true, OutsourceItemName: "Custom Gold Trophy", OutsourceSupplier: "QA Trophy Co", UnitCost: 1500m, IsCostSettled: true)
                },
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 1500m,
                PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.WalkIn,
                Notes: "QA Bill 3 - Pending + Outsource + PrevPending", HasReceipt: true,
                ReturnAmount: 0m, PreviousPendingAmount: 500m));
            await svc.SettlePendingSaleAsync(bill3.Id, PaymentMethod.Card, 1000m);

            // Bill 4: Returned Sale (must be 0 impact on sales/profit/cash, stock restored)
            var bill4 = await svc.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "QA Returned Customer", CustomerPhone: "03001000004",
                UserId: adminUserId, SalesmanId: smAliId,
                Items: new List<CreateSaleItemDto> { new(batId, 1, 1500m, 0) },
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 1500m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                Notes: "QA Bill 4 - Returned", HasReceipt: true));
            await svc.ReturnSaleAsync(bill4.Id);

            // Bill 5: Cancelled Sale with PayLater down payment (must be 0 impact, stock restored)
            var bill5 = await svc.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "QA Cancelled Customer", CustomerPhone: "03001000005",
                UserId: adminUserId, SalesmanId: smUsmanId,
                Items: new List<CreateSaleItemDto> { new(dumbbellId, 2, 1000m, 0, ProductVariantId: v2kgId, SelectedSize: "2kg", SelectedColor: "Black") },
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 500m,
                PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.WalkIn,
                Notes: "QA Bill 5 - Cancelled", HasReceipt: true));
            await svc.CancelSaleAsync(bill5.Id);
        }

        // Verify ALL 9 modules match expected round numbers!
        await AssertFullSystemSynchronizationAsync(
            qaDbPath, DateTime.Today,
            expectedGrossSales: 10300m,
            expectedNetProductRevenue: 9800m,
            expectedCogs: 6900m,
            expectedAdjustedExpenses: 500m,
            expectedCashSales: 4500m,
            expectedCardSales: 3800m,
            expectedPending: 2000m);

        // Verify final inventory counts
        using (var db = new POSBillingDbContext(CreateFileDbOptions(qaDbPath)))
        {
            Assert.Equal(17, (await db.Products.AsNoTracking().FirstAsync(p => p.Id == batId)).CurrentStock);
            Assert.Equal(18, (await db.Products.AsNoTracking().FirstAsync(p => p.Id == dumbbellId)).CurrentStock);
            Assert.Equal(10, (await db.ProductVariants.AsNoTracking().FirstAsync(v => v.Id == v2kgId)).CurrentStock);
            Assert.Equal(8, (await db.ProductVariants.AsNoTracking().FirstAsync(v => v.Id == v5kgId)).CurrentStock);
            Assert.Equal(50, (await db.Products.AsNoTracking().FirstAsync(p => p.Id == ropeId)).CurrentStock);

            // Checkpoint WAL so the .db file is completely self-contained before zipping into .posbak
            await db.Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(TRUNCATE);");
        }

        SqliteConnection.ClearAllPools();

        // Package into standard .posbak archive ready for Settings -> Restore Database!
        using (var archive = ZipFile.Open(qaBakPath, ZipArchiveMode.Create))
        {
            archive.CreateEntryFromFile(qaDbPath, "POSBilling.db", CompressionLevel.Optimal);
        }

        Assert.True(File.Exists(qaBakPath));
        _output.WriteLine($"Generated verified QA Test Backup: {qaBakPath}");
    }
}
