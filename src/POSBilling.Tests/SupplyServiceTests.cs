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
using Xunit;

namespace POSBilling.Tests;

public class SupplyServiceTests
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

        var cat = new Category { Id = 1, Name = "Sports Gear" };
        context.Categories.Add(cat);
        context.SaveChanges();

        return (context, connection);
    }

    [Fact]
    public async Task CreateShipmentAsync_Import_IncrementsStock_AndUpdatesPurchasePrice()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                Name = "Nike Football Premier",
                CategoryId = 1,
                CurrentStock = 10,
                PurchasePrice = 2500m,
                SellingPrice = 3500m,
                IsActive = true
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            var supplyService = new SupplyService(context);

            var createDto = new SupplyShipmentDto
            {
                PartyName = "Nike Global Distributors",
                ContactPhone = "03001234567",
                InvoiceNumber = "IMP-001",
                OrderDate = DateTime.Today,
                Type = SupplyType.Import,
                ShipmentStatus = ShipmentStatus.Received,
                PaidAmount = 15000m,
                Items = new List<SupplyShipmentItemDto>
                {
                    new SupplyShipmentItemDto
                    {
                        ProductId = 1,
                        ProductName = "Nike Football Premier",
                        Quantity = 20,
                        UnitPrice = 2800m
                    }
                }
            };

            var result = await supplyService.CreateShipmentAsync(createDto);

            Assert.NotNull(result);
            Assert.Equal(56000m, result.TotalAmount);
            Assert.Equal(15000m, result.PaidAmount);
            Assert.Equal(41000m, result.RemainingAmount);
            Assert.Equal(PaymentStatus.Partial, result.PaymentStatus);

            var updatedProd = await context.Products.FindAsync(1);
            Assert.NotNull(updatedProd);
            Assert.Equal(30, updatedProd.CurrentStock); // 10 + 20
            Assert.Equal(2800m, updatedProd.PurchasePrice); // updated to latest cost
        }
    }

    [Fact]
    public async Task CreateShipmentAsync_Export_DecrementsStock()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                Name = "Cricket Bat Pro",
                CategoryId = 1,
                CurrentStock = 50,
                PurchasePrice = 4000m,
                SellingPrice = 6000m,
                IsActive = true
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            var supplyService = new SupplyService(context);

            var createDto = new SupplyShipmentDto
            {
                PartyName = "Dubai Sports Club",
                InvoiceNumber = "EXP-001",
                OrderDate = DateTime.Today,
                Type = SupplyType.Export,
                ShipmentStatus = ShipmentStatus.Shipped,
                PaidAmount = 18000m,
                Items = new List<SupplyShipmentItemDto>
                {
                    new SupplyShipmentItemDto
                    {
                        ProductId = 1,
                        ProductName = "Cricket Bat Pro",
                        Quantity = 15,
                        UnitPrice = 5000m
                    }
                }
            };

            var result = await supplyService.CreateShipmentAsync(createDto);

            Assert.NotNull(result);
            Assert.Equal(75000m, result.TotalAmount);

            var updatedProd = await context.Products.FindAsync(1);
            Assert.NotNull(updatedProd);
            Assert.Equal(35, updatedProd.CurrentStock); // 50 - 15
        }
    }

    [Fact]
    public async Task MultiVariantBreakdown_CorrectlyUpdatesVariantStock()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                Name = "Running Shoes",
                CategoryId = 1,
                CurrentStock = 0,
                PurchasePrice = 3000m,
                SellingPrice = 4500m,
                IsActive = true,
                ProductVariants = new List<ProductVariant>
                {
                    new ProductVariant { Id = 10, Size = "42", Color = "Black", CurrentStock = 2 },
                    new ProductVariant { Id = 11, Size = "43", Color = "Black", CurrentStock = 3 }
                }
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            var supplyService = new SupplyService(context);

            var createDto = new SupplyShipmentDto
            {
                PartyName = "Shoe Wholesaler",
                InvoiceNumber = "IMP-002",
                OrderDate = DateTime.Today,
                Type = SupplyType.Import,
                ShipmentStatus = ShipmentStatus.Received,
                Items = new List<SupplyShipmentItemDto>
                {
                    new SupplyShipmentItemDto
                    {
                        ProductId = 1,
                        ProductName = "Running Shoes",
                        ProductVariantId = 10,
                        SelectedSize = "42",
                        SelectedColor = "Black",
                        Quantity = 8,
                        UnitPrice = 3200m
                    },
                    new SupplyShipmentItemDto
                    {
                        ProductId = 1,
                        ProductName = "Running Shoes",
                        ProductVariantId = 11,
                        SelectedSize = "43",
                        SelectedColor = "Black",
                        Quantity = 12,
                        UnitPrice = 3200m
                    }
                }
            };

            await supplyService.CreateShipmentAsync(createDto);

            var v10 = await context.ProductVariants.FindAsync(10);
            var v11 = await context.ProductVariants.FindAsync(11);
            var prod = await context.Products.FindAsync(1);

            Assert.NotNull(v10);
            Assert.NotNull(v11);
            Assert.NotNull(prod);

            Assert.Equal(10, v10.CurrentStock); // 2 + 8
            Assert.Equal(15, v11.CurrentStock); // 3 + 12
            Assert.Equal(20, prod.CurrentStock); // 0 + 20
        }
    }

    [Fact]
    public async Task DeleteShipmentAsync_ReversesStock()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                Name = "Tennis Racket",
                CategoryId = 1,
                CurrentStock = 5,
                PurchasePrice = 5000m,
                SellingPrice = 7500m,
                IsActive = true
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            var supplyService = new SupplyService(context);

            var shipment = await supplyService.CreateShipmentAsync(new SupplyShipmentDto
            {
                PartyName = "Tennis Co",
                InvoiceNumber = "IMP-003",
                OrderDate = DateTime.Today,
                Type = SupplyType.Import,
                ShipmentStatus = ShipmentStatus.Received,
                PaidAmount = 10000m,
                Items = new List<SupplyShipmentItemDto>
                {
                    new SupplyShipmentItemDto
                    {
                        ProductId = 1,
                        ProductName = "Tennis Racket",
                        Quantity = 10,
                        UnitPrice = 5000m
                    }
                }
            });

            var p1 = await context.Products.FindAsync(1);
            Assert.Equal(15, p1!.CurrentStock);

            var deleted = await supplyService.DeleteShipmentAsync(shipment.Id);
            Assert.True(deleted);

            var pAfter = await context.Products.FindAsync(1);
            Assert.Equal(5, pAfter!.CurrentStock);
        }
    }

    [Fact]
    public async Task BillMatchingService_MatchesExactAndLearnsAlias()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                Name = "Wilson Blade 98 V8 Tennis Racket",
                Barcode = "8877665544",
                CategoryId = 1,
                CurrentStock = 10,
                IsActive = true
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            var matchService = new BillMatchingService(context);

            var items = new List<OcrParsedItemDto>
            {
                new OcrParsedItemDto { LineNumber = 1, RawDescription = "8877665544" },
                new OcrParsedItemDto { LineNumber = 2, RawDescription = "Wilson Blade 98 Tennis Racket" },
                new OcrParsedItemDto { LineNumber = 3, RawDescription = "WLSN-BLD-98-V8" }
            };

            // Initial Match
            await matchService.MatchOcrItemsWithProductsAsync(items);

            Assert.Equal(1, items[0].MatchedProductId);
            Assert.Equal("OK", items[0].MatchStatus);

            Assert.Equal(1, items[1].MatchedProductId);
            Assert.True(items[1].Confidence >= 0.6);

            // Learn Alias for item 3
            await matchService.MemorizeProductAliasAsync(1, "WLSN-BLD-98-V8");

            // Re-match item 3
            var rematchItems = new List<OcrParsedItemDto>
            {
                new OcrParsedItemDto { LineNumber = 1, RawDescription = "WLSN-BLD-98-V8" }
            };
            await matchService.MatchOcrItemsWithProductsAsync(rematchItems);

            Assert.Equal(1, rematchItems[0].MatchedProductId);
            Assert.Equal("OK", rematchItems[0].MatchStatus);
            Assert.True(rematchItems[0].Confidence >= 0.95);
        }
    }
}
