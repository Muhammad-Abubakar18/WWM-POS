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

public class OutsourceProductTests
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

        // Seed default test user and category
        var user = new User
        {
            Id = 1,
            Username = "admin",
            PasswordHash = "hash",
            FullName = "Administrator",
            Role = UserRole.Owner,
            IsActive = true
        };
        var category = new Category { Id = 1, Name = "Cricket Equipment" };
        context.Users.Add(user);
        context.Categories.Add(category);
        context.SaveChanges();

        return (context, connection);
    }

    [Fact]
    public async Task CreateSaleAsync_WithOutsourceItem_DoesNotDeductStockAndFlagsPendingCost()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var productRepo = new ProductRepository(context);
            var saleRepo = new SaleRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var dto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Ali Khan",
                CustomerPhone: "03001234567",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(
                        ProductId: null,
                        Quantity: 2,
                        UnitPrice: 2500m,
                        DiscountPercent: 0,
                        IsOutsourced: true,
                        OutsourceItemName: "Yonex Badminton Racket",
                        OutsourceSupplier: "Sports Zone Neighbor",
                        UnitCost: 0,
                        IsCostSettled: false
                    )
                },
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 5000m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var result = await saleService.CreateSaleAsync(dto);

            Assert.NotNull(result);
            Assert.True(result.IsOutsourced);
            Assert.True(result.HasPendingOutsourceCost);

            // Verify holding queue query returns this bill
            var pendingBills = (await saleService.GetOutsourceBillsAsync(pendingCostOnly: true)).ToList();
            Assert.Single(pendingBills);
            Assert.Equal("Ali Khan", pendingBills[0].CustomerName);
            Assert.Equal(5000m, pendingBills[0].TotalBill);
            Assert.True(pendingBills[0].HasPendingOutsourceCost);
        }
    }

    [Fact]
    public async Task SettleOutsourceCostAsync_UpdatesUnitCostAndSettlesInvoiceCleanProfit()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var productRepo = new ProductRepository(context);
            var saleRepo = new SaleRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // 1. Create sale with arranged neighbor product (Selling Price = 3,500 PKR)
            var dto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Usman Sports",
                CustomerPhone: "03219876543",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(
                        ProductId: null,
                        Quantity: 1,
                        UnitPrice: 3500m,
                        DiscountPercent: 0,
                        IsOutsourced: true,
                        OutsourceItemName: "CA Gold Plus Bat",
                        OutsourceSupplier: "Ahmed Shop",
                        UnitCost: 0,
                        IsCostSettled: false
                    )
                },
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 3500m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var sale = await saleService.CreateSaleAsync(dto);
            var outsourceItem = sale.Items.First(i => i.IsOutsourced);

            // 2. Settle purchase base cost paid to neighbor (2,800 PKR) -> Clean Profit: 700 PKR (20% margin)
            var settleSuccess = await saleService.SettleOutsourceCostAsync(
                saleId: sale.Id,
                saleItemId: outsourceItem.Id,
                unitCost: 2800m,
                supplierName: "Ahmed Shop"
            );

            Assert.True(settleSuccess);

            // 3. Verify bill is now fully settled
            var settledBills = (await saleService.GetOutsourceBillsAsync(pendingCostOnly: false)).ToList();
            var settledBill = settledBills.FirstOrDefault(b => b.SaleId == sale.Id);

            Assert.NotNull(settledBill);
            Assert.False(settledBill.HasPendingOutsourceCost);
            Assert.Equal(3500m, settledBill.TotalBill);
            Assert.Equal(2800m, settledBill.TotalCost);
            Assert.Equal(700m, settledBill.TotalProfit);
            Assert.Equal(20.0m, settledBill.ProfitMarginPercent);
        }
    }

    [Fact]
    public async Task UpdateSaleAsync_AddAndRemoveProduct_AdjustsStockAndTotalsCorrectly()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var productRepo = new ProductRepository(context);
            var saleRepo = new SaleRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // 1. Seed two products with stock 10 each
            var prod1 = new Product { Name = "Cricket Ball", CategoryId = 1, SellingPrice = 500, PurchasePrice = 300, CurrentStock = 10, IsActive = true };
            var prod2 = new Product { Name = "Bat Grip", CategoryId = 1, SellingPrice = 200, PurchasePrice = 100, CurrentStock = 10, IsActive = true };
            context.Products.AddRange(prod1, prod2);
            await context.SaveChangesAsync();

            // 2. Create initial sale with 2x Cricket Ball
            var createDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer 1",
                CustomerPhone: "03001112233",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: prod1.Id, Quantity: 2, UnitPrice: 500m, DiscountPercent: 0)
                },
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 1000m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var sale = await saleService.CreateSaleAsync(createDto);
            var initialItem = sale.Items.First();

            // Verify stock of prod1 is now 8
            var p1AfterSale = await productRepo.GetByIdAsync(prod1.Id);
            Assert.Equal(8, p1AfterSale!.CurrentStock);

            // 3. Edit receipt: Remove Cricket Ball, Add 3x Bat Grip
            var updateDto = new UpdateSaleDto(
                SaleId: sale.Id,
                CustomerName: "Customer 1",
                CustomerPhone: "03001112233",
                SalesmanId: null,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 600m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: 0, // new item
                        Quantity: 3,
                        UnitPrice: 200m,
                        DiscountPercent: 0,
                        ProductId: prod2.Id,
                        ProductName: prod2.Name
                    )
                }
            );

            var updatedSale = await saleService.UpdateSaleAsync(updateDto);

            // 4. Verify financial totals
            Assert.Single(updatedSale.Items);
            Assert.Equal(600m, updatedSale.TotalAmount);
            Assert.Equal("Bat Grip", updatedSale.Items.First().ProductName);

            // 5. Verify stock of prod1 was RESTORED (8 -> 10)
            var p1AfterEdit = await productRepo.GetByIdAsync(prod1.Id);
            Assert.Equal(10, p1AfterEdit!.CurrentStock);

            // 6. Verify stock of prod2 was DEDUCTED (10 -> 7)
            var p2AfterEdit = await productRepo.GetByIdAsync(prod2.Id);
            Assert.Equal(7, p2AfterEdit!.CurrentStock);
        }
    }

    [Fact]
    public async Task CreateSaleAsync_PayLaterWithInitialPayment_RecordsPartialDownPaymentAndPendingStatus()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var productRepo = new ProductRepository(context);
            var saleRepo = new SaleRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var product = new Product { Name = "Cricket Helmet", CategoryId = 1, SellingPrice = 1000, PurchasePrice = 600, CurrentStock = 10, IsActive = true };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            // Total: 1,000 PKR, Initial Down Payment: 500 PKR
            var createDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Tariq Mahmood",
                CustomerPhone: "03009998877",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: product.Id, Quantity: 1, UnitPrice: 1000m, DiscountPercent: 0)
                },
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 500m,
                PaymentMethod: PaymentMethod.PayLater,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var sale = await saleService.CreateSaleAsync(createDto);

            Assert.Equal(1000m, sale.TotalAmount);
            Assert.Equal(500m, sale.PaidAmount);
            Assert.Equal(SaleStatus.Pending, sale.Status);

            // Verify initial payment record
            var payments = await context.Payments.Where(p => p.SaleId == sale.Id).ToListAsync();
            Assert.Single(payments);
            Assert.Equal(500m, payments[0].Amount);

            // Verify pending bills query
            var pendingSales = (await saleService.GetPendingSalesAsync()).ToList();
            var pendingItem = pendingSales.FirstOrDefault(s => s.Id == sale.Id);
            Assert.NotNull(pendingItem);
            Assert.Equal(500m, pendingItem.TotalAmount - pendingItem.PaidAmount);

            // Settle remaining 500 PKR
            var settled = await saleService.SettlePendingSaleAsync(sale.Id, PaymentMethod.Cash, 500m);
            Assert.True(settled);

            var completedSale = await saleService.GetByIdAsync(sale.Id);
            Assert.NotNull(completedSale);
            Assert.Equal(1000m, completedSale.PaidAmount);
            Assert.Equal(SaleStatus.Completed, completedSale.Status);
        }
    }

    [Fact]
    public async Task UpdateSaleAsync_ChangePaymentMethodToPayLater_UpdatesStatusToPendingAndAppearsInPendingBills()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var productRepo = new ProductRepository(context);
            var saleRepo = new SaleRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var product = new Product { Name = "Tennis Racket", CategoryId = 1, SellingPrice = 5000, PurchasePrice = 3000, CurrentStock = 5, IsActive = true };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            // 1. Create completed Cash sale
            var createDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Ali Khan",
                CustomerPhone: "03001234567",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: product.Id, Quantity: 1, UnitPrice: 5000m, DiscountPercent: 0)
                },
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 5000m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var sale = await saleService.CreateSaleAsync(createDto);
            Assert.Equal(SaleStatus.Completed, sale.Status);
            Assert.Equal(PaymentMethod.Cash, sale.PaymentMethod);

            // Should NOT be in pending sales
            var initialPending = (await saleService.GetPendingSalesAsync()).ToList();
            Assert.DoesNotContain(initialPending, s => s.Id == sale.Id);

            // 2. Edit sale: Change payment method to PayLater with 0 paid
            var updateDto = new UpdateSaleDto(
                SaleId: sale.Id,
                CustomerName: "Ali Khan",
                CustomerPhone: "03001234567",
                SalesmanId: null,
                PaymentMethod: PaymentMethod.PayLater,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 0m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: sale.Items.First().Id,
                        Quantity: 1,
                        UnitPrice: 5000m,
                        DiscountPercent: 0,
                        ProductId: product.Id,
                        ProductName: product.Name
                    )
                }
            );

            var updatedSale = await saleService.UpdateSaleAsync(updateDto);

            // Verify status changed to Pending
            Assert.Equal(SaleStatus.Pending, updatedSale.Status);
            Assert.Equal(PaymentMethod.PayLater, updatedSale.PaymentMethod);
            Assert.Equal(0m, updatedSale.PaidAmount);

            // Verify sale now appears in Pending Bills
            var pendingSales = (await saleService.GetPendingSalesAsync()).ToList();
            var pendingItem = pendingSales.FirstOrDefault(s => s.Id == sale.Id);
            Assert.NotNull(pendingItem);
            Assert.Equal(5000m, pendingItem.TotalAmount - pendingItem.PaidAmount);

            // 3. Edit again: Change payment method back to Cash
            var updateBackDto = new UpdateSaleDto(
                SaleId: sale.Id,
                CustomerName: "Ali Khan",
                CustomerPhone: "03001234567",
                SalesmanId: null,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0,
                TaxPercent: 0,
                PaidAmount: 5000m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: sale.Items.First().Id,
                        Quantity: 1,
                        UnitPrice: 5000m,
                        DiscountPercent: 0,
                        ProductId: product.Id,
                        ProductName: product.Name
                    )
                }
            );

            var updatedBackSale = await saleService.UpdateSaleAsync(updateBackDto);
            Assert.Equal(SaleStatus.Completed, updatedBackSale.Status);
            Assert.Equal(PaymentMethod.Cash, updatedBackSale.PaymentMethod);

            // Should no longer appear in pending sales
            var finalPending = (await saleService.GetPendingSalesAsync()).ToList();
            Assert.DoesNotContain(finalPending, s => s.Id == sale.Id);
        }
    }
}
