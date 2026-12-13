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

public class SaleHistorySyncAndIntegrityTests
{
    private (POSBillingDbContext Context, SqliteConnection Connection) CreateInMemoryDb()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<POSBillingDbContext>()
            .UseSqlite(connection)
            .Options;
        var context = new POSBillingDbContext(options);
        context.Database.EnsureCreated();

        context.Users.Add(new User
        {
            Id = 1,
            Username = "owner",
            PasswordHash = "hash",
            FullName = "Shop Owner",
            Role = UserRole.Owner,
            IsActive = true
        });
        context.Categories.Add(new Category { Id = 1, Name = "Sports" });
        context.Salesmen.AddRange(
            new Salesman { Id = 1, Name = "Ali", CommissionRate = 5m, IsActive = true },
            new Salesman { Id = 2, Name = "Usman", CommissionRate = 10m, IsActive = true }
        );
        context.SaveChanges();
        context.ChangeTracker.Clear();

        return (context, connection);
    }

    [Fact]
    public async Task UpdateSaleAsync_WhenSecondItemFailsValidation_RollsBackTransactionAndClearsChangeTracker()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var p1 = new Product { Name = "Bat", CategoryId = 1, PurchasePrice = 500, SellingPrice = 1000, CurrentStock = 10, IsActive = true };
            var p2 = new Product { Name = "Ball", CategoryId = 1, PurchasePrice = 100, SellingPrice = 200, CurrentStock = 2, IsActive = true };
            context.Products.AddRange(p1, p2);
            await context.SaveChangesAsync();

            var saleService = new SaleService(new SaleRepository(context), new ProductRepository(context), context);

            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Test Buyer", CustomerPhone: "03001112222",
                UserId: 1, SalesmanId: 1,
                Items: new List<CreateSaleItemDto>
                {
                    new(p1.Id, 2, 1000m, 0),
                    new(p2.Id, 1, 200m, 0)
                },
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 2200m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true));

            // Stock now: p1 = 8, p2 = 1
            // Attempt invalid edit: p1 qty 2 -> 5 (valid, needs 3 of 8), p2 qty 1 -> 10 (INVALID, only 1 left!)
            var badEdit = new UpdateSaleDto(
                SaleId: sale.Id, CustomerName: "Changed Name", CustomerPhone: "03009998888",
                SalesmanId: 2, PaymentMethod: PaymentMethod.Card, OrderType: OrderType.Online,
                DiscountAmount: 100, TaxPercent: 0, PaidAmount: 5000m,
                Items: new List<UpdateSaleItemDto>
                {
                    new(sale.Items[0].Id, 5, 1000m, 0, ProductId: p1.Id, ProductName: p1.Name),
                    new(sale.Items[1].Id, 10, 200m, 0, ProductId: p2.Id, ProductName: p2.Name)
                });

            await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.UpdateSaleAsync(badEdit));

            // Trigger an unrelated SaveChangesAsync on the same shared DbContext — must NOT commit rolled-back mutations!
            context.Expenses.Add(new Expense { Description = "Tea", Amount = 50m, ExpenseDate = DateTime.Today, IsAdjusted = true });
            await context.SaveChangesAsync();

            // Verify DB is 100% untouched
            var dbP1 = await context.Products.AsNoTracking().FirstAsync(x => x.Id == p1.Id);
            var dbP2 = await context.Products.AsNoTracking().FirstAsync(x => x.Id == p2.Id);
            var dbSale = await saleService.GetByIdAsync(sale.Id);

            Assert.Equal(8, dbP1.CurrentStock);
            Assert.Equal(1, dbP2.CurrentStock);
            Assert.NotNull(dbSale);
            Assert.Equal(2200m, dbSale!.TotalAmount);
            Assert.Equal(1, dbSale.SalesmanId);
            Assert.Equal(PaymentMethod.Cash, dbSale.PaymentMethod);
            Assert.Equal(2, dbSale.Items.First(i => i.ProductId == p1.Id).Quantity);
            Assert.False(await context.Customers.AsNoTracking().AnyAsync(c => c.Phone == "03009998888"));
        }
    }

    [Fact]
    public async Task UpdateSaleAsync_PaymentsSync_AcrossPayLaterInstallmentsAndMethodSwitches_MatchesAllReportsAndLedger()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var p = new Product { Name = "Racket", CategoryId = 1, PurchasePrice = 3000, SellingPrice = 5000, CurrentStock = 10, IsActive = true };
            context.Products.Add(p);
            await context.SaveChangesAsync();

            var saleRepo = new SaleRepository(context);
            var prodRepo = new ProductRepository(context);
            var expRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, prodRepo, context);
            var reportService = new ReportService(saleRepo, prodRepo, expRepo, context);
            var pdfService = new ReportPdfService(context);
            var customerService = new CustomerService(context);

            // 1. Create PayLater sale: Total 5000, Initial Paid 2000 -> Pending 3000
            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Hassan", CustomerPhone: "03111234567",
                UserId: 1, SalesmanId: 1,
                Items: new List<CreateSaleItemDto> { new(p.Id, 1, 5000m, 0) },
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 2000m,
                PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true));

            // 2. Settle 1500 via Cash -> Total Paid = 3500, Pending = 1500
            await saleService.SettlePendingSaleAsync(sale.Id, PaymentMethod.Cash, 1500m);

            var paymentsAfterSettle = await context.Payments.AsNoTracking().Where(x => x.SaleId == sale.Id).ToListAsync();
            Assert.Equal(2, paymentsAfterSettle.Count);
            Assert.Equal(3500m, paymentsAfterSettle.Sum(x => x.Amount));

            // 3. Edit in Sale History: lower PaidAmount to 2500 -> Payments table MUST trim to exact 2500!
            await saleService.UpdateSaleAsync(new UpdateSaleDto(
                SaleId: sale.Id, CustomerName: "Hassan", CustomerPhone: "03111234567",
                SalesmanId: 1, PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.WalkIn,
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 2500m,
                Items: new List<UpdateSaleItemDto> { new(sale.Items[0].Id, 1, 5000m, 0, ProductId: p.Id, ProductName: p.Name) }));

            var paymentsAfterTrim = await context.Payments.AsNoTracking().Where(x => x.SaleId == sale.Id).ToListAsync();
            Assert.Equal(2500m, paymentsAfterTrim.Sum(x => x.Amount));

            var dash1 = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            var dailySales1 = (await reportService.GetDailySalesReportAsync(DateTime.Today, DateTime.Today)).Single();
            var pdf1 = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Owner");
            var ledger1 = await customerService.GetCustomerLedgerAsync(sale.CustomerId!.Value);

            Assert.Equal(5000m, dash1.GrandTotal);
            Assert.Equal(2500m, dash1.CashSales);
            Assert.Equal(2500m, dash1.TotalPendingAmount);
            Assert.Equal(dash1.CashSales, dailySales1.CashSales);
            Assert.Equal(dash1.CashSales, pdf1.Financials.CashSales);
            Assert.Equal(dash1.TotalPendingAmount, pdf1.Financials.PendingSalesAmount);
            Assert.Equal(2500m, ledger1!.Summary.CurrentBalance);

            // 4. Edit in Sale History: switch to Card & PaidAmount = 5000 -> Fully settled, Payments sum == 5000!
            var cleared = await saleService.UpdateSaleAsync(new UpdateSaleDto(
                SaleId: sale.Id, CustomerName: "Hassan", CustomerPhone: "03111234567",
                SalesmanId: 1, PaymentMethod: PaymentMethod.Card, OrderType: OrderType.WalkIn,
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 5000m,
                Items: new List<UpdateSaleItemDto> { new(sale.Items[0].Id, 1, 5000m, 0, ProductId: p.Id, ProductName: p.Name) }));

            Assert.Equal(SaleStatus.Completed, cleared.Status);
            var paymentsAfterClear = await context.Payments.AsNoTracking().Where(x => x.SaleId == sale.Id).ToListAsync();
            Assert.Equal(5000m, paymentsAfterClear.Sum(x => x.Amount));

            var dash2 = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            var pdf2 = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Owner");
            var ledger2 = await customerService.GetCustomerLedgerAsync(sale.CustomerId!.Value);
            var pendingList = (await saleService.GetPendingSalesAsync()).ToList();

            Assert.Equal(0m, dash2.TotalPendingAmount);
            Assert.Equal(0m, pdf2.Financials.PendingSalesAmount);
            Assert.Equal(5000m, dash2.CashSales + dash2.CardSales);
            Assert.Equal(5000m, pdf2.Financials.CashSales + pdf2.Financials.CardSales);
            Assert.Equal(0m, ledger2!.Summary.CurrentBalance);
            Assert.Empty(pendingList);
        }
    }

    [Fact]
    public async Task CashSale_EditedToPartialPending_ThenSettled_PreservesInitialCashEverywhere()
    {
        // Regression test for real client bug (Sale #595): initial cash must NOT vanish when later settled!
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var p = new Product { Name = "Kit Bag", CategoryId = 1, PurchasePrice = 4000, SellingPrice = 7450, CurrentStock = 5, IsActive = true };
            context.Products.Add(p);
            await context.SaveChangesAsync();

            var saleRepo = new SaleRepository(context);
            var prodRepo = new ProductRepository(context);
            var expRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, prodRepo, context);
            var reportService = new ReportService(saleRepo, prodRepo, expRepo, context);
            var pdfService = new ReportPdfService(context);
            var customerService = new CustomerService(context);

            // 1. Direct Cash sale (7450)
            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Bilal", CustomerPhone: "03219876543",
                UserId: 1, SalesmanId: 1,
                Items: new List<CreateSaleItemDto> { new(p.Id, 1, 7450m, 0) },
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 7450m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true));

            // 2. Edit in Sale History: PaidAmount reduced to 4000 -> Status Pending (remaining 3450)
            var edited = await saleService.UpdateSaleAsync(new UpdateSaleDto(
                SaleId: sale.Id, CustomerName: "Bilal", CustomerPhone: "03219876543",
                SalesmanId: 1, PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 4000m,
                Items: new List<UpdateSaleItemDto> { new(sale.Items[0].Id, 1, 7450m, 0, ProductId: p.Id, ProductName: p.Name) }));

            Assert.Equal(SaleStatus.Pending, edited.Status);
            Assert.Equal(3450m, edited.PendingAmount);

            // 3. Settle remaining 3450 via Cash
            await saleService.SettlePendingSaleAsync(sale.Id, PaymentMethod.Cash, 3450m);

            // Verify full 7450 cash is preserved in Payments, Dashboard, Daily Sales, PDF, and Customer Ledger!
            var payments = await context.Payments.AsNoTracking().Where(x => x.SaleId == sale.Id).ToListAsync();
            Assert.Equal(7450m, payments.Sum(x => x.Amount));

            var dash = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            var daily = (await reportService.GetDailySalesReportAsync(DateTime.Today, DateTime.Today)).Single();
            var pdf = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Owner");
            var ledger = await customerService.GetCustomerLedgerAsync(sale.CustomerId!.Value);

            Assert.Equal(7450m, dash.CashSales);
            Assert.Equal(7450m, daily.CashSales);
            Assert.Equal(7450m, pdf.Financials.CashSales);
            Assert.Equal(0m, ledger!.Summary.CurrentBalance);
        }
    }

    [Fact]
    public async Task CashSale_WithChangeGiven_NeverInflatesCashInDrawerOrCustomerLedger()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var p = new Product { Name = "Gloves", CategoryId = 1, PurchasePrice = 600, SellingPrice = 1000, CurrentStock = 10, IsActive = true };
            context.Products.Add(p);
            await context.SaveChangesAsync();

            var saleRepo = new SaleRepository(context);
            var prodRepo = new ProductRepository(context);
            var expRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, prodRepo, context);
            var reportService = new ReportService(saleRepo, prodRepo, expRepo, context);
            var pdfService = new ReportPdfService(context);
            var customerService = new CustomerService(context);

            // Customer gives PKR 5,000 note for PKR 1,000 bill (PKR 4,000 change returned)
            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Zain", CustomerPhone: "03331112233",
                UserId: 1, SalesmanId: 1,
                Items: new List<CreateSaleItemDto> { new(p.Id, 1, 1000m, 0) },
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 5000m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true));

            Assert.Equal(4000m, sale.ChangeAmount);

            var dash = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            var daily = (await reportService.GetDailySalesReportAsync(DateTime.Today, DateTime.Today)).Single();
            var pdf = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Owner");
            var ledger = await customerService.GetCustomerLedgerAsync(sale.CustomerId!.Value);

            Assert.Equal(1000m, dash.CashSales);
            Assert.Equal(1000m, dash.NetCashInDrawer);
            Assert.Equal(1000m, daily.CashSales);
            Assert.Equal(1000m, pdf.Financials.CashSales);
            Assert.Equal(1000m, ledger!.Summary.TotalCredit);
            Assert.Equal(0m, ledger.Summary.CurrentBalance);
        }
    }

    [Fact]
    public async Task CancelledAndReturnedSales_ExcludedFromAllReportsAndCannotBeEditedOrDoubleRestocked()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var p = new Product { Name = "Helmet", CategoryId = 1, PurchasePrice = 1000, SellingPrice = 2000, CurrentStock = 10, IsActive = true };
            context.Products.Add(p);
            await context.SaveChangesAsync();

            var saleRepo = new SaleRepository(context);
            var prodRepo = new ProductRepository(context);
            var expRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, prodRepo, context);
            var reportService = new ReportService(saleRepo, prodRepo, expRepo, context);
            var pdfService = new ReportPdfService(context);
            var customerService = new CustomerService(context);

            var sale1 = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Omar", CustomerPhone: "03451112233",
                UserId: 1, SalesmanId: 1,
                Items: new List<CreateSaleItemDto> { new(p.Id, 2, 2000m, 0) },
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 4000m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true));

            var sale2 = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Omar", CustomerPhone: "03451112233",
                UserId: 1, SalesmanId: 1,
                Items: new List<CreateSaleItemDto> { new(p.Id, 1, 2000m, 0) },
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 500m,
                PaymentMethod: PaymentMethod.PayLater, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true));

            // Return sale1, Cancel sale2
            Assert.True(await saleService.ReturnSaleAsync(sale1.Id));
            Assert.True(await saleService.CancelSaleAsync(sale2.Id));

            // Stock must be fully restored to 10
            Assert.Equal(10, (await context.Products.AsNoTracking().FirstAsync(x => x.Id == p.Id)).CurrentStock);

            // Attempting to cancel already-returned sale1 MUST fail and NOT double-restore stock!
            Assert.False(await saleService.CancelSaleAsync(sale1.Id));
            Assert.Equal(10, (await context.Products.AsNoTracking().FirstAsync(x => x.Id == p.Id)).CurrentStock);

            // Attempting to edit Cancelled or Returned sale MUST throw!
            var editReturned = new UpdateSaleDto(
                sale1.Id, "Omar", "03451112233", 1, PaymentMethod.Cash, OrderType.WalkIn, 0, 0, 4000m,
                new List<UpdateSaleItemDto> { new(sale1.Items[0].Id, 2, 2000m, 0, ProductId: p.Id, ProductName: p.Name) });
            await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.UpdateSaleAsync(editReturned));

            var editCancelled = new UpdateSaleDto(
                sale2.Id, "Omar", "03451112233", 1, PaymentMethod.Cash, OrderType.WalkIn, 0, 0, 2000m,
                new List<UpdateSaleItemDto> { new(sale2.Items[0].Id, 1, 2000m, 0, ProductId: p.Id, ProductName: p.Name) });
            await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.UpdateSaleAsync(editCancelled));

            // Every single report & dashboard must show 0!
            var dash = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            var dailySales = (await reportService.GetDailySalesReportAsync(DateTime.Today, DateTime.Today)).ToList();
            var dailyProfit = (await reportService.GetDailyProfitReportAsync(DateTime.Today, DateTime.Today)).ToList();
            var pdf = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Owner");
            var repoTotal = await saleRepo.GetTotalSalesAsync(DateTime.Today, DateTime.Today.AddDays(1).AddTicks(-1));
            var pending = (await saleService.GetPendingSalesAsync()).ToList();
            var ledger = await customerService.GetCustomerLedgerAsync(sale1.CustomerId!.Value);

            Assert.Equal(0m, dash.GrandTotal);
            Assert.Equal(0m, dash.RawProfit);
            Assert.Equal(0m, dash.CashSales);
            Assert.Equal(0m, dash.TotalPendingAmount);
            Assert.Empty(dailySales);
            Assert.Empty(dailyProfit);
            Assert.Equal(0m, pdf.Financials.GrossSales);
            Assert.Equal(0m, pdf.Financials.RawProfit);
            Assert.Equal(0m, pdf.Financials.CashSales);
            Assert.Equal(0m, repoTotal);
            Assert.Empty(pending);
            Assert.Equal(0m, ledger!.Summary.TotalDebit);
            Assert.Equal(0m, ledger.Summary.CurrentBalance);
        }
    }

    [Fact]
    public async Task UpdateSaleAsync_VariantAndOutsourceCosts_AndInactiveVariantReactivation_RecalculateAccurately()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var prod = new Product
            {
                Name = "Weight Plate", CategoryId = 1, PurchasePrice = 300m, SellingPrice = 500m,
                CurrentStock = 10, Unit = "Pcs", IsActive = true
            };
            context.Products.Add(prod);
            await context.SaveChangesAsync();

            var v1 = new ProductVariant
            {
                ProductId = prod.Id, Size = "5kg", Color = "Black",
                PurchasePrice = 400m, AdditionalPrice = 100m, CurrentStock = 10, IsActive = true
            };
            context.ProductVariants.Add(v1);
            await context.SaveChangesAsync();

            var saleRepo = new SaleRepository(context);
            var prodRepo = new ProductRepository(context);
            var expRepo = new ExpenseRepository(context);
            var saleService = new SaleService(saleRepo, prodRepo, context);
            var reportService = new ReportService(saleRepo, prodRepo, expRepo, context);
            var pdfService = new ReportPdfService(context);

            // Create sale: 1x Variant (Cost 400, Sell 600) + 1x Outsource (Cost 1000, Sell 1500)
            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Gym", CustomerPhone: "03005556677",
                UserId: 1, SalesmanId: 1,
                Items: new List<CreateSaleItemDto>
                {
                    new(prod.Id, 1, 600m, 0, ProductVariantId: v1.Id, SelectedSize: "5kg", SelectedColor: "Black"),
                    new(null, 1, 1500m, 0, IsOutsourced: true, OutsourceItemName: "Custom Bench", OutsourceSupplier: "Local", UnitCost: 1000m, IsCostSettled: true)
                },
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 2100m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true));

            var varItem = sale.Items.First(i => !i.IsOutsourced);
            var outItem = sale.Items.First(i => i.IsOutsourced);

            // Edit in Sale History: Variant Qty 1 -> 3, Outsource Qty 1 -> 2 (passing UnitCost = 0 to simulate unchanged unit cost)
            var updated = await saleService.UpdateSaleAsync(new UpdateSaleDto(
                SaleId: sale.Id, CustomerName: "Gym", CustomerPhone: "03005556677",
                SalesmanId: 2, PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                DiscountAmount: 100m, TaxPercent: 0, PaidAmount: 4700m,
                Items: new List<UpdateSaleItemDto>
                {
                    new(varItem.Id, 3, 600m, 0, ProductId: prod.Id, ProductVariantId: v1.Id, ProductName: prod.Name),
                    new(outItem.Id, 2, 1500m, 0, UnitCost: 0m, IsOutsourced: true, OutsourceItemName: "Custom Bench")
                }));

            // Verify exact costs: Variant = 3 * 400 = 1200, Outsource = 2 * 1000 = 2000 => Total COGS = 3200
            // SubTotal = 1800 + 3000 = 4800, Discount = 100 => Net Revenue = 4700 => Profit = 4700 - 3200 = 1500!
            Assert.Equal(1200m, updated.Items.First(i => !i.IsOutsourced).TotalCost);
            Assert.Equal(2000m, updated.Items.First(i => i.IsOutsourced).TotalCost);
            Assert.Equal("Usman", updated.SalesmanName);

            // Stock: 10 - 3 = 7
            var dbVar = await context.ProductVariants.AsNoTracking().FirstAsync(x => x.Id == v1.Id);
            var dbProd = await context.Products.AsNoTracking().FirstAsync(x => x.Id == prod.Id);
            Assert.Equal(7, dbVar.CurrentStock);
            Assert.Equal(7, dbProd.CurrentStock);

            // Reports parity
            var dash = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            var profitGrid = (await reportService.GetDailyProfitReportAsync(DateTime.Today, DateTime.Today)).Single();
            var pdf = await pdfService.FetchReportDataAsync(DateTime.Today, DateTime.Today, "Owner");

            Assert.Equal(1500m, dash.RawProfit);
            Assert.Equal(1500m, profitGrid.Profit);
            Assert.Equal(1500m, pdf.Financials.RawProfit);
            Assert.Equal(3200m, profitGrid.Cost);
            Assert.Equal(3200m, pdf.Financials.TotalCostOfGoods);

            // Now deactivate variant v1, then remove varItem in edit -> v1 must reactivate AND parent stock must include restored 3!
            var trackedV1 = await context.ProductVariants.FirstAsync(x => x.Id == v1.Id);
            trackedV1.IsActive = false;
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            await saleService.UpdateSaleAsync(new UpdateSaleDto(
                SaleId: sale.Id, CustomerName: "Gym", CustomerPhone: "03005556677",
                SalesmanId: 2, PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn,
                DiscountAmount: 0, TaxPercent: 0, PaidAmount: 3000m,
                Items: new List<UpdateSaleItemDto>
                {
                    new(outItem.Id, 2, 1500m, 0, UnitCost: 1000m, IsOutsourced: true, OutsourceItemName: "Custom Bench")
                }));

            var restoredV1 = await context.ProductVariants.AsNoTracking().FirstAsync(x => x.Id == v1.Id);
            var restoredProd = await context.Products.AsNoTracking().FirstAsync(x => x.Id == prod.Id);
            Assert.True(restoredV1.IsActive);
            Assert.Equal(10, restoredV1.CurrentStock);
            Assert.Equal(10, restoredProd.CurrentStock);
        }
    }

    [Fact]
    public async Task DatabaseRepairService_RepairPaymentSynchronization_HealsMissingDuplicateAndOrphanedPaymentsIdempotently()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            // Sale A (Sale #595 pattern): Total 7450, Paid 7450, but only 1 Payment of 3450 (missing 4000 initial)
            var saleA = new Sale
            {
                InvoiceNumber = "INV-A", SaleDate = DateTime.Today.AddDays(-2),
                SubTotal = 7450, TotalAmount = 7450, PaidAmount = 7450,
                PaymentMethod = PaymentMethod.Cash, Status = SaleStatus.Completed,
                Payments = new List<Payment>
                {
                    new() { Method = PaymentMethod.Cash, Amount = 3450, PaidAt = DateTime.Today.AddDays(-1), Reference = "Settlement" }
                }
            };

            // Sale B (Sale #982 pattern): Total 17900, Paid 17900, but 3 duplicate Payments totaling 53700
            var saleB = new Sale
            {
                InvoiceNumber = "INV-B", SaleDate = DateTime.Today.AddDays(-3),
                SubTotal = 17900, TotalAmount = 17900, PaidAmount = 17900,
                PaymentMethod = PaymentMethod.Cash, Status = SaleStatus.Completed,
                Payments = new List<Payment>
                {
                    new() { Method = PaymentMethod.Cash, Amount = 17900, PaidAt = DateTime.Today.AddDays(-2), Reference = "Dup 1" },
                    new() { Method = PaymentMethod.Cash, Amount = 17900, PaidAt = DateTime.Today.AddDays(-2).AddMinutes(8), Reference = "Dup 2" },
                    new() { Method = PaymentMethod.Cash, Amount = 17900, PaidAt = DateTime.Today.AddDays(-2).AddHours(2), Reference = "Final" }
                }
            };

            // Sale C: Cancelled sale with orphaned Payment
            var saleC = new Sale
            {
                InvoiceNumber = "INV-C", SaleDate = DateTime.Today.AddDays(-1),
                SubTotal = 1000, TotalAmount = 1000, PaidAmount = 450,
                PaymentMethod = PaymentMethod.PayLater, Status = SaleStatus.Cancelled,
                Payments = new List<Payment>
                {
                    new() { Method = PaymentMethod.Cash, Amount = 450, PaidAt = DateTime.Today.AddDays(-1), Reference = "Orphan" }
                }
            };

            context.Sales.AddRange(saleA, saleB, saleC);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            int repairedFirst = await DatabaseRepairService.RepairPaymentSynchronizationAsync(context);
            Assert.Equal(3, repairedFirst);

            // Second run must be completely idempotent (0 repairs)
            context.ChangeTracker.Clear();
            int repairedSecond = await DatabaseRepairService.RepairPaymentSynchronizationAsync(context);
            Assert.Equal(0, repairedSecond);

            // Verify exact healed balances
            Assert.Equal(7450m, (await context.Payments.Where(p => p.SaleId == saleA.Id).Select(p => p.Amount).ToListAsync()).Sum());
            var bPayments = await context.Payments.Where(p => p.SaleId == saleB.Id).ToListAsync();
            Assert.Single(bPayments);
            Assert.Equal(17900m, bPayments[0].Amount);
            Assert.Equal("Final", bPayments[0].Reference);
            Assert.Empty(await context.Payments.Where(p => p.SaleId == saleC.Id).ToListAsync());
        }
    }

    [Fact]
    public async Task DashboardSummary_TotalReceived_SeparatesNewBillsPaidAndPriorDayClearedPendingDetails()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var customer = new Customer { Id = 1, Name = "Hassan Raza", Phone = "0300-5555555" };
            context.Customers.Add(customer);

            var yesterday = DateTime.Today.AddDays(-1).AddHours(14);
            var today = DateTime.Today.AddHours(11);

            // 1. Prior-day pending sale (5000 total) settled today (5000 paid today via Cash)
            var oldPendingSale = new Sale
            {
                Id = 1,
                InvoiceNumber = "INV-OLD-001",
                CustomerId = 1,
                SaleDate = yesterday,
                SubTotal = 5000m,
                TotalAmount = 5000m,
                PaidAmount = 5000m,
                PaymentMethod = PaymentMethod.PayLater,
                Status = SaleStatus.Completed,
                Payments = new List<Payment>
                {
                    new() { Method = PaymentMethod.Cash, Amount = 5000m, PaidAt = today, Reference = "Settled today" }
                }
            };

            // 2. Today's new sale (3000 total, 2000 paid today via Card/EasyPaisa, 1000 still pending)
            var newSale = new Sale
            {
                Id = 2,
                InvoiceNumber = "INV-NEW-002",
                CustomerId = 1,
                SaleDate = today,
                SubTotal = 3000m,
                TotalAmount = 3000m,
                PaidAmount = 2000m,
                PaymentMethod = PaymentMethod.Card,
                Status = SaleStatus.Pending,
                Payments = new List<Payment>
                {
                    new() { Method = PaymentMethod.Card, Amount = 2000m, PaidAt = today, Reference = "EasyPaisa" }
                }
            };

            context.Sales.AddRange(oldPendingSale, newSale);
            await context.SaveChangesAsync();

            var reportService = new ReportService(
                new SaleRepository(context),
                new ProductRepository(context),
                new ExpenseRepository(context),
                context);

            var summary = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);

            // Total Sales (New Bills) must ONLY include today's new bill (3000), NOT old pending (5000)
            Assert.Equal(3000m, summary.GrandTotal);
            Assert.Equal(1000m, summary.TotalPendingAmount);

            // Money received today = 5000 (old pending) + 2000 (new bill) = 7000
            Assert.Equal(5000m, summary.CashSales);
            Assert.Equal(2000m, summary.CardSales);
            Assert.Equal(7000m, summary.TotalAmountReceived);
            Assert.Equal(5000m, summary.OldPendingRecoveredAmount);
            Assert.Equal(2000m, summary.NewBillsPaidAmount);

            Assert.NotNull(summary.ClearedPendingDetails);
            Assert.Single(summary.ClearedPendingDetails!);
            Assert.Equal("INV-OLD-001", summary.ClearedPendingDetails![0].InvoiceNumber);
            Assert.Equal("Hassan Raza", summary.ClearedPendingDetails![0].CustomerName);
            Assert.Equal(5000m, summary.ClearedPendingDetails![0].Amount);
        }
    }

    [Fact]
    public async Task InventoryReport_ComputesPurchaseValueAndSaleValuePerProduct()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            context.Products.AddRange(
                new Product { Id = 101, Name = "Dumbbell Set", CategoryId = 1, CurrentStock = 5, MinimumStock = 2, PurchasePrice = 1000m, SellingPrice = 1500m, IsActive = true },
                new Product { Id = 102, Name = "Yoga Mat", CategoryId = 1, CurrentStock = 10, MinimumStock = 3, PurchasePrice = 400m, SellingPrice = 650m, IsActive = true }
            );
            await context.SaveChangesAsync();

            var reportService = new ReportService(
                new SaleRepository(context),
                new ProductRepository(context),
                new ExpenseRepository(context),
                context);

            var rows = (await reportService.GetInventoryReportAsync()).ToList();

            Assert.Equal(2, rows.Count);
            var dumbbell = rows.First(r => r.ProductName == "Dumbbell Set");
            Assert.Equal(5000m, dumbbell.TotalValue);
            Assert.Equal(7500m, dumbbell.SaleValue);

            var mat = rows.First(r => r.ProductName == "Yoga Mat");
            Assert.Equal(4000m, mat.TotalValue);
            Assert.Equal(6500m, mat.SaleValue);
        }
    }

    [Fact]
    public async Task ProductService_NonVariant_SavesAndUpdatesDirectStock()
    {
        var (context, connection) = CreateInMemoryDb();
        using (connection)
        using (context)
        {
            var productService = new ProductService(
                new ProductRepository(context),
                new CategoryRepository(context),
                new BrandRepository(context));

            var created = await productService.CreateAsync(new CreateProductDto(
                Name: "Punching Bag 4 Feet",
                Barcode: "PB-4FT",
                Description: "Heavy bag",
                CategoryId: 1,
                BrandId: null,
                Size: null,
                Color: null,
                Sport: "Boxing",
                Material: "PU Leather",
                Gender: null,
                ParentProductId: null,
                WarrantyDays: null,
                PurchasePrice: 4500m,
                SellingPrice: 6500m,
                ImagePath: null,
                Variants: null,
                Unit: "Pcs",
                CurrentStock: 12,
                MinimumStock: 3
            ));

            Assert.Equal(12, created.CurrentStock);
            Assert.Equal(3, created.MinimumStock);

            await productService.UpdateAsync(created.Id, new CreateProductDto(
                Name: "Punching Bag 4 Feet",
                Barcode: "PB-4FT",
                Description: "Heavy bag",
                CategoryId: 1,
                BrandId: null,
                Size: null,
                Color: null,
                Sport: "Boxing",
                Material: "PU Leather",
                Gender: null,
                ParentProductId: null,
                WarrantyDays: null,
                PurchasePrice: 4500m,
                SellingPrice: 6500m,
                ImagePath: null,
                Variants: new List<CreateProductVariantDto>(),
                Unit: "Pcs",
                CurrentStock: 20,
                MinimumStock: 4
            ));

            var updated = await productService.GetByIdAsync(created.Id);
            Assert.NotNull(updated);
            Assert.Equal(20, updated!.CurrentStock);
            Assert.Equal(4, updated.MinimumStock);
        }
    }
}
