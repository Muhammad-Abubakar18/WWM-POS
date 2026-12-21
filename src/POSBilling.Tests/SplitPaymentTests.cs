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

public class SplitPaymentTests
{
    private static (POSBillingDbContext Context, SqliteConnection Connection) CreateInMemoryDbContext()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<POSBillingDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new POSBillingDbContext(options);
        context.Database.EnsureCreated();
        return (context, connection);
    }

    private static async Task<(Product Product, User User)> SeedBasicAsync(POSBillingDbContext context)
    {
        var user = new User
        {
            Id = 1,
            Username = "cashier",
            FullName = "Cashier",
            PasswordHash = "hash",
            Role = UserRole.Cashier,
            IsActive = true
        };
        var cat = new Category { Name = "Jackets", IsActive = true };
        context.Users.Add(user);
        context.Categories.Add(cat);
        await context.SaveChangesAsync();

        var product = new Product
        {
            Name = "Leather Jacket",
            CategoryId = cat.Id,
            PurchasePrice = 3000m,
            SellingPrice = 5000m,
            CurrentStock = 10,
            Unit = "Pcs",
            IsActive = true
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();
        return (product, user);
    }

    [Fact]
    public async Task SplitPayment_CashAndEasyPaisa_SyncsPaymentsReportServiceAndExcludesFromPendingHistory()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var (product, user) = await SeedBasicAsync(context);
            var saleService = new SaleService(new SaleRepository(context), new ProductRepository(context), context);

            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Ali",
                CustomerPhone: "03001234567",
                UserId: user.Id,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new(product.Id, 1, 5000m, 0m) },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 5000m,
                PaymentMethod: PaymentMethod.Split,
                OrderType: OrderType.WalkIn,
                Notes: "[Split: Cash 2000 + EasyPaisa 3000]",
                HasReceipt: true,
                CashPaidAmount: 2000m,
                OnlinePaidAmount: 3000m,
                OnlinePaymentChannel: "EasyPaisa"
            ));

            Assert.Equal(PaymentMethod.Split, sale.PaymentMethod);
            Assert.Equal(5000m, sale.TotalAmount);
            Assert.Equal(5000m, sale.PaidAmount);
            Assert.Equal(0m, sale.ChangeAmount);
            Assert.NotNull(sale.Payments);
            Assert.Equal(2, sale.Payments!.Count);
            Assert.Equal(2000m, sale.Payments.First(p => p.Method == PaymentMethod.Cash).Amount);
            Assert.Equal(3000m, sale.Payments.First(p => p.Method == PaymentMethod.Card).Amount);

            // ReportService must aggregate Cash = 2000 and Online (EasyPaisa) = 3000 with no double counting
            var reportService = new ReportService(new SaleRepository(context), new ProductRepository(context), new ExpenseRepository(context), context);
            var summary = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today.AddDays(1));
            Assert.Equal(5000m, summary.GrandTotal);
            Assert.Equal(2000m, summary.CashSales);
            Assert.Equal(3000m, summary.CardSales);
            Assert.Equal(3000m, summary.OnlineBreakdown!.EasyPaisa);
            Assert.Equal(2000m, summary.NetCashInDrawer);

            // Completed Split sale must NOT appear in Pending Bills History
            var pendingHistory = (await saleService.GetPendingSalesHistoryAsync()).ToList();
            Assert.DoesNotContain(pendingHistory, h => h.SaleId == sale.Id);
        }
    }

    [Fact]
    public async Task SplitPayment_WithCashChange_RecordsNetCashRetained()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var (product, user) = await SeedBasicAsync(context);
            var saleService = new SaleService(new SaleRepository(context), new ProductRepository(context), context);

            // Bill = 5000, Cash given = 2500, Online = 3000 => Change = 500 => NetCash = 2000, NetOnline = 3000
            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Walk-in",
                CustomerPhone: null,
                UserId: user.Id,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new(product.Id, 1, 5000m, 0m) },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 5500m,
                PaymentMethod: PaymentMethod.Split,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true,
                CashPaidAmount: 2500m,
                OnlinePaidAmount: 3000m,
                OnlinePaymentChannel: "JazzCash"
            ));

            Assert.Equal(500m, sale.ChangeAmount);
            Assert.Equal(2000m, sale.Payments!.First(p => p.Method == PaymentMethod.Cash).Amount);
            Assert.Equal(3000m, sale.Payments!.First(p => p.Method == PaymentMethod.Card).Amount);
        }
    }

    [Fact]
    public async Task SplitPayment_UnderpaidOrNegative_ThrowsInvalidOperationException()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var (product, user) = await SeedBasicAsync(context);
            var saleService = new SaleService(new SaleRepository(context), new ProductRepository(context), context);

            await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Walk-in", CustomerPhone: null, UserId: user.Id, SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new(product.Id, 1, 5000m, 0m) },
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 4000m,
                PaymentMethod: PaymentMethod.Split, OrderType: OrderType.WalkIn,
                Notes: null, HasReceipt: true, CashPaidAmount: 1500m, OnlinePaidAmount: 2500m)));
        }
    }
}
