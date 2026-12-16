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
using POSBilling.Data.Seed;
using Xunit;

namespace POSBilling.Tests;

public class SystemSynchronizationAndBrandingTests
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
        return (context, connection);
    }

    [Fact]
    public async Task DbSeeder_SeedsWalkAndWearMall_MensWearCategories_AndOnlyPcsAndPairUnits()
    {
        var tempDb = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"wwm_seed_test_{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<POSBillingDbContext>()
                .UseSqlite($"Data Source={tempDb}")
                .Options;

            using (var context = new POSBillingDbContext(options))
            {
                await DbSeeder.SeedAsync(context);

                // Simulate legacy data (old sports category + extra unit + old BusinessName) and re-run seeder
                context.Categories.Add(new Category { Name = "Cricket Equipment", Description = "Legacy", IsActive = true });
                context.UnitsOfMeasure.Add(new UnitOfMeasure { Name = "Kilogram", Symbol = "Kg", IsActive = true });
                await context.Database.ExecuteSqlRawAsync("UPDATE Settings SET Value = 'HS fitness & sports' WHERE Key = 'BusinessName';");
                await context.SaveChangesAsync();

                await DbSeeder.SeedAsync(context);

                var businessName = await context.Settings
                    .Where(s => s.Key == "BusinessName")
                    .Select(s => s.Value)
                    .FirstOrDefaultAsync();
                Assert.Equal("Walk & Wear Mall", businessName);

                var activeUnits = await context.UnitsOfMeasure
                    .Where(u => u.IsActive)
                    .Select(u => u.Symbol)
                    .ToListAsync();
                Assert.Equal(2, activeUnits.Count);
                Assert.Contains("Pcs", activeUnits);
                Assert.Contains("Pair", activeUnits);

                var activeCategoryNames = await context.Categories
                    .Where(c => c.IsActive)
                    .Select(c => c.Name)
                    .ToListAsync();

                Assert.Contains("Jackets", activeCategoryNames);
                Assert.Contains("Casual Shirts", activeCategoryNames);
                Assert.Contains("Formal Shirts", activeCategoryNames);
                Assert.Contains("Polo Shirts", activeCategoryNames);
                Assert.Contains("Shoes", activeCategoryNames);
                Assert.DoesNotContain(activeCategoryNames, c =>
                    c.Contains("Cricket", StringComparison.OrdinalIgnoreCase) ||
                    c.Contains("Fitness", StringComparison.OrdinalIgnoreCase) ||
                    c.Contains("Sport", StringComparison.OrdinalIgnoreCase));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (System.IO.File.Exists(tempDb)) System.IO.File.Delete(tempDb); } catch { }
        }
    }

    [Fact]
    public async Task ProductRepository_GetByBarcodeAsync_MatchesProductBarcodeAndVariantSku()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var cat = new Category { Id = 1, Name = "Jackets" };
            context.Categories.Add(cat);
            context.Products.Add(new Product
            {
                Id = 1,
                Name = "Leather Jacket",
                CategoryId = 1,
                Barcode = "WWM-10000001",
                SellingPrice = 4500m,
                PurchasePrice = 3000m,
                Unit = "Pcs",
                IsActive = true
            });
            context.ProductVariants.Add(new ProductVariant
            {
                Id = 1,
                ProductId = 1,
                Color = "Black",
                Size = "L",
                Sku = "WWM-10000002",
                CurrentStock = 4,
                IsActive = true
            });
            await context.SaveChangesAsync();

            var repo = new ProductRepository(context);

            var byMain = await repo.GetByBarcodeAsync("WWM-10000001");
            var byVariant = await repo.GetByBarcodeAsync("WWM-10000002");
            var missing = await repo.GetByBarcodeAsync("WWM-99999999");

            Assert.NotNull(byMain);
            Assert.Equal(1, byMain!.Id);
            Assert.NotNull(byVariant);
            Assert.Equal(1, byVariant!.Id);
            Assert.Null(missing);
        }
    }

    [Fact]
    public async Task BarcodeGeneratorService_DecimalOffsetsAndFontSizes_RoundTripAndClamp()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var service = new BarcodeGeneratorService(context, new SettingService(context));
            await service.SaveLabelSettingsAsync(new LabelSettingsDto
            {
                PrinterName = "4BARCODE 3B-365B",
                WidthMm = 50,
                HeightMm = 25,
                DefaultCodeType = BarcodeCodeType.QrCode,
                ShowStoreName = true,
                ShowPrice = true,
                ProductFontSize = 8.5f,
                PriceFontSize = 9.0f,
                CodeSizePercent = 85,
                OffsetXmm = -1.5f,
                OffsetYmm = 2.5f
            });

            var loaded = await service.GetLabelSettingsAsync();
            Assert.Equal("4BARCODE 3B-365B", loaded.PrinterName);
            Assert.Equal(50, loaded.WidthMm);
            Assert.Equal(25, loaded.HeightMm);
            Assert.Equal(BarcodeCodeType.QrCode, loaded.DefaultCodeType);
            Assert.Equal(8.5f, loaded.ProductFontSize);
            Assert.Equal(9.0f, loaded.PriceFontSize);
            Assert.Equal(85, loaded.CodeSizePercent);
            Assert.Equal(-1.5f, loaded.OffsetXmm);
            Assert.Equal(2.5f, loaded.OffsetYmm);
        }
    }

    [Fact]
    public async Task EndToEnd_SaleWithVariantAndDiscount_SynchronizesStockCOGSAndReports()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var catShoes = new Category { Id = 1, Name = "Shoes" };
            var catJackets = new Category { Id = 2, Name = "Jackets" };
            context.Categories.AddRange(catShoes, catJackets);
            context.Users.Add(new User
            {
                Id = 1,
                Username = "cashier",
                PasswordHash = "hash",
                FullName = "Test Cashier",
                Role = UserRole.Cashier,
                IsActive = true
            });

            var shoes = new Product
            {
                Id = 1,
                Name = "Formal Leather Shoes",
                CategoryId = 1,
                Barcode = "WWM-20000001",
                Unit = "Pair",
                PurchasePrice = 2000m,
                SellingPrice = 3500m,
                CurrentStock = 10,
                IsActive = true
            };
            var shoeVariant = new ProductVariant
            {
                Id = 1,
                ProductId = 1,
                Color = "Brown",
                Size = "42",
                Sku = "WWM-20000002",
                PurchasePrice = 2200m,
                AdditionalPrice = 500m,
                CurrentStock = 10,
                IsActive = true
            };
            var jacket = new Product
            {
                Id = 2,
                Name = "Denim Jacket",
                CategoryId = 2,
                Barcode = "WWM-30000001",
                Unit = "Pcs",
                PurchasePrice = 1800m,
                SellingPrice = 3000m,
                CurrentStock = 5,
                IsActive = true
            };
            context.Products.AddRange(shoes, jacket);
            context.ProductVariants.Add(shoeVariant);
            await context.SaveChangesAsync();

            var saleService = new SaleService(new SaleRepository(context), new ProductRepository(context), context);
            var reportService = new ReportService(new SaleRepository(context), new ProductRepository(context), new ExpenseRepository(context), context);

            // Sell 2 pairs of Shoes (4000 each = 8000) + 1 Jacket (3000) with 500 bill discount => Net 10500
            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: null,
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new(1, 2, 4000m, 0m, 1, "42", "Brown"),
                    new(2, 1, 3000m, 0m, null, null, null)
                },
                DiscountAmount: 500m,
                TaxPercent: 0m,
                PaidAmount: 10500m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            ));

            Assert.Equal(11000m, sale.SubTotal);
            Assert.Equal(10500m, sale.TotalAmount);
            Assert.Equal(10500m, sale.PaidAmount);

            // Verify Stock Sync
            var updatedVariant = await context.ProductVariants.FindAsync(1);
            var updatedJacket = await context.Products.FindAsync(2);
            Assert.Equal(8, updatedVariant!.CurrentStock);
            Assert.Equal(4, updatedJacket!.CurrentStock);

            // Verify Report Sync: COGS = (2 * 2200) + (1 * 1800) = 6200; Gross Profit = 10500 - 6200 = 4300
            var summary = await reportService.GetDashboardSummaryAsync(DateTime.Today, DateTime.Today);
            Assert.Equal(10500m, summary.GrandTotal);
            Assert.Equal(10500m, summary.CashSales);
            Assert.Equal(500m, summary.TotalDiscount);
            Assert.Equal(4300m, summary.RawProfit);
            Assert.Equal(4300m, summary.NetProfit);
        }
    }

    [Fact]
    public async Task SalesmanService_CreateUpdateDelete_OnSameDbContext_DoesNotThrowTrackingConflict()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var service = new SalesmanService(new SalesmanRepository(context));

            var created = await service.CreateAsync(new CreateSalesmanDto("Ali Khan", "03001234567", null, 5m, CommissionBasis.PercentOfProfit));
            Assert.Equal(CommissionBasis.PercentOfProfit, created.CommissionBasis);

            await service.UpdateAsync(created.Id, new CreateSalesmanDto("Ali Khan Updated", "03009999999", "ali@wwm.com", 75m, CommissionBasis.PerUnit));
            var updated = await service.GetByIdAsync(created.Id);
            Assert.NotNull(updated);
            Assert.Equal(CommissionBasis.PerUnit, updated!.CommissionBasis);
            Assert.Equal(75m, updated.CommissionRate);

            await service.DeleteAsync(created.Id);

            var allActive = (await service.GetAllAsync()).ToList();
            Assert.Empty(allActive);
        }
    }

    [Theory]
    [InlineData(CommissionBasis.PercentOfSale, 10, 450)]   // 10% of (5000 - 500 = 4500) = 450
    [InlineData(CommissionBasis.PercentOfProfit, 20, 300)] // 20% of (4500 - 3000 = 1500) = 300
    [InlineData(CommissionBasis.PerUnit, 50, 150)]         // 3 units * 50 PKR = 150
    public void CommissionCalculator_AllThreeModes_CalculateAccuratelyAndExcludeCancelled(
        CommissionBasis basis, decimal rate, decimal expectedCommission)
    {
        var sales = new List<Sale>
        {
            new()
            {
                Id = 1,
                SubTotal = 5000m,
                DiscountAmount = 500m,
                ReturnAmount = 0m,
                Status = SaleStatus.Completed,
                SaleItems = new List<SaleItem>
                {
                    new() { Quantity = 2, TotalCost = 2000m, TotalPrice = 3000m },
                    new() { Quantity = 1, TotalCost = 1000m, TotalPrice = 2000m }
                }
            },
            new()
            {
                Id = 2,
                SubTotal = 9999m,
                Status = SaleStatus.Cancelled,
                SaleItems = new List<SaleItem>
                {
                    new() { Quantity = 5, TotalCost = 1000m, TotalPrice = 9999m }
                }
            }
        };

        var result = POSBilling.Business.Helpers.CommissionCalculator.Calculate(sales, rate, basis);

        Assert.Equal(4500m, result.NetSaleRevenue);
        Assert.Equal(1500m, result.Profit);
        Assert.Equal(3, result.UnitsSold);
        Assert.Equal(expectedCommission, result.CommissionAmount);
    }
}
