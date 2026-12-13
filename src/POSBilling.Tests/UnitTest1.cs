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

public class PreviousPendingAmountTests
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
        var category = new Category { Id = 1, Name = "Cricket" };
        var product = new Product
        {
            Id = 1,
            CategoryId = 1,
            Name = "Bat",
            SellingPrice = 1000m,
            PurchasePrice = 600m,
            CurrentStock = 10
        };
        context.Users.Add(user);
        context.Categories.Add(category);
        context.Products.Add(product);
        context.SaveChanges();

        return (context, connection);
    }

    [Fact]
    public async Task CreateSaleAsync_WithPreviousPending_AddsPendingToGrandTotal_CashPayment()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var productRepo = new ProductRepository(context);
            var saleRepo = new SaleRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // Item = 1000, PrevPending = 500 => Total = 1500
            var dto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Test Customer",
                CustomerPhone: "03001234567",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 1, UnitPrice: 1000m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 1500m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true,
                ReturnAmount: 0m,
                PreviousPendingAmount: 500m
            );

            var sale = await saleService.CreateSaleAsync(dto);

            Assert.Equal(1000m, sale.SubTotal);
            Assert.Equal(500m, sale.PreviousPendingAmount);
            Assert.Equal(1500m, sale.TotalAmount);
            Assert.Equal(1500m, sale.PaidAmount);
            Assert.Equal(SaleStatus.Completed, sale.Status);
        }
    }

    [Fact]
    public async Task CreateSaleAsync_WithPreviousPending_PayLater_ProceedsAsPendingBalance()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var productRepo = new ProductRepository(context);
            var saleRepo = new SaleRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // Item = 1000, PrevPending = 500 => Total = 1500, Paid advance = 300 => Remaining = 1200
            var dto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Credit Customer",
                CustomerPhone: "03009999999",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 1, UnitPrice: 1000m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 300m,
                PaymentMethod: PaymentMethod.PayLater,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true,
                ReturnAmount: 0m,
                PreviousPendingAmount: 500m
            );

            var sale = await saleService.CreateSaleAsync(dto);

            Assert.Equal(1500m, sale.TotalAmount);
            Assert.Equal(500m, sale.PreviousPendingAmount);
            Assert.Equal(300m, sale.PaidAmount);
            Assert.Equal(1200m, sale.PendingAmount);
            Assert.Equal(SaleStatus.Pending, sale.Status);
        }
    }
}