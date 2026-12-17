using System;
using System.Collections.Generic;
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

public class UpdateSaleValidationTests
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
        var category = new Category { Id = 1, Name = "Gym Equipment" };
        context.Users.Add(user);
        context.Categories.Add(category);
        context.SaveChanges();

        return (context, connection);
    }

    [Fact]
    public async Task UpdateSale_ExceedingAvailableStock_ThrowsInvalidOperationException()
    {
        // Total Stock in Shop = 10
        // Sold in Billing = 8 => CurrentStock becomes 2
        // In Sale History Edit: user tries to set Qty = 11 (needs 3 more, but only 2 available!)
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Dumbbell 2kg",
                PurchasePrice = 30m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 8, UnitPrice: 50m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 400m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var createdSale = await saleService.CreateSaleAsync(saleDto);

            // Verify stock after sale is 2
            var prodAfterSale = await productRepo.GetByIdAsync(1);
            Assert.Equal(2, prodAfterSale!.CurrentStock);

            // Try to update receipt to 11 pieces
            var updateDto = new UpdateSaleDto(
                createdSale.Id,
                CustomerName: "Customer A",
                CustomerPhone: null,
                SalesmanId: null,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 550m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: createdSale.Items[0].Id,
                        Quantity: 11, // 11 exceeds available stock (2 in shop + 8 in receipt = 10)
                        UnitPrice: 50m,
                        DiscountPercent: 0m,
                        CustomPrices: null,
                        UnitCost: 30m,
                        OutsourceSupplier: null,
                        IsCostSettled: false,
                        ProductId: 1,
                        ProductVariantId: null,
                        ProductName: "Dumbbell 2kg",
                        SelectedSize: null,
                        SelectedColor: null,
                        IsOutsourced: false,
                        OutsourceItemName: null
                    )
                }
            );

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.UpdateSaleAsync(updateDto));
            Assert.Contains("Insufficient stock", ex.Message);
        }
    }

    [Fact]
    public async Task UpdateSale_PriceLessThanPurchasePrice_ThrowsInvalidOperationException()
    {
        // PurchasePrice = 30, SellingPrice = 50
        // User tries to set UnitPrice = 25 (below PurchasePrice 30)
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Dumbbell 2kg",
                PurchasePrice = 30m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 2, UnitPrice: 50m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 100m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var createdSale = await saleService.CreateSaleAsync(saleDto);

            // Try to update receipt with UnitPrice = 25 (less than purchase price 30)
            var updateDto = new UpdateSaleDto(
                createdSale.Id,
                CustomerName: "Customer A",
                CustomerPhone: null,
                SalesmanId: null,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 50m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: createdSale.Items[0].Id,
                        Quantity: 2,
                        UnitPrice: 25m, // Invalid: less than purchase price 30
                        DiscountPercent: 0m,
                        CustomPrices: null,
                        UnitCost: 30m,
                        OutsourceSupplier: null,
                        IsCostSettled: false,
                        ProductId: 1,
                        ProductVariantId: null,
                        ProductName: "Dumbbell 2kg",
                        SelectedSize: null,
                        SelectedColor: null,
                        IsOutsourced: false,
                        OutsourceItemName: null
                    )
                }
            );

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.UpdateSaleAsync(updateDto));
            Assert.Contains("cannot be less than purchase price", ex.Message);
        }
    }

    [Fact]
    public async Task UpdateSale_PriceBetweenPurchaseAndSellingPrice_Succeeds()
    {
        // PurchasePrice = 30, SellingPrice = 50 -> UnitPrice = 40 is allowed
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Dumbbell 2kg",
                PurchasePrice = 30m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var createdSale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 2, UnitPrice: 50m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 100m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            ));

            var updateDto = new UpdateSaleDto(
                createdSale.Id,
                CustomerName: "Customer A",
                CustomerPhone: null,
                SalesmanId: null,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 80m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: createdSale.Items[0].Id,
                        Quantity: 2,
                        UnitPrice: 40m, // Valid: >= PurchasePrice (30) and < SellingPrice (50)
                        DiscountPercent: 0m,
                        CustomPrices: null,
                        UnitCost: 30m,
                        OutsourceSupplier: null,
                        IsCostSettled: false,
                        ProductId: 1,
                        ProductVariantId: null,
                        ProductName: "Dumbbell 2kg",
                        SelectedSize: null,
                        SelectedColor: null,
                        IsOutsourced: false,
                        OutsourceItemName: null
                    )
                }
            );

            var updated = await saleService.UpdateSaleAsync(updateDto);
            Assert.Equal(40m, updated.Items[0].UnitPrice);
            Assert.Equal(80m, updated.TotalAmount);
        }
    }

    [Fact]
    public async Task UpdateSale_ValidQuantityAndPrice_SucceedsAndAdjustsInventoryProperly()
    {
        // Total Stock in Shop = 10
        // Sold in Billing = 8 => CurrentStock becomes 2
        // Update receipt to 10 (needs 2 more pieces, which exactly matches remaining stock of 2)
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Dumbbell 2kg",
                PurchasePrice = 30m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 8, UnitPrice: 50m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 400m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var createdSale = await saleService.CreateSaleAsync(saleDto);

            // Update receipt to 10 pieces at 50 PKR
            var updateDto = new UpdateSaleDto(
                createdSale.Id,
                CustomerName: "Customer A",
                CustomerPhone: null,
                SalesmanId: null,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 500m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: createdSale.Items[0].Id,
                        Quantity: 10, // Valid: 8 + 2 = 10 total
                        UnitPrice: 50m,
                        DiscountPercent: 0m,
                        CustomPrices: null,
                        UnitCost: 30m,
                        OutsourceSupplier: null,
                        IsCostSettled: false,
                        ProductId: 1,
                        ProductVariantId: null,
                        ProductName: "Dumbbell 2kg",
                        SelectedSize: null,
                        SelectedColor: null,
                        IsOutsourced: false,
                        OutsourceItemName: null
                    )
                }
            );

            var updatedSale = await saleService.UpdateSaleAsync(updateDto);
            Assert.Equal(500m, updatedSale.TotalAmount);
            Assert.Equal(10, updatedSale.Items[0].Quantity);

            // CurrentStock in shop should now be 0 (2 - 2)
            var prodAfterUpdate = await productRepo.GetByIdAsync(1);
            Assert.Equal(0, prodAfterUpdate!.CurrentStock);
        }
    }

    [Fact]
    public async Task CreateSale_PriceBelowPurchasePrice_ThrowsInvalidOperationException()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Grip Tape",
                PurchasePrice = 20m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 1, UnitPrice: 15m, DiscountPercent: 0) // Below PurchasePrice 20
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 15m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.CreateSaleAsync(saleDto));
            Assert.Contains("cannot be less than purchase price", ex.Message);
        }
    }

    [Fact]
    public async Task CreateSale_PriceBetweenPurchaseAndSellingPrice_Succeeds()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Grip Tape",
                PurchasePrice = 20m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 2, UnitPrice: 40m, DiscountPercent: 0) // Between 20 and 50
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 80m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var sale = await saleService.CreateSaleAsync(saleDto);
            Assert.Equal(80m, sale.TotalAmount);
            Assert.Equal(40m, sale.Items[0].UnitPrice);
        }
    }

    [Fact]
    public async Task CreateSale_ExceedingStock_ThrowsInvalidOperationException()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Grip Tape",
                PurchasePrice = 20m,
                SellingPrice = 50m,
                CurrentStock = 5
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 6, UnitPrice: 50m, DiscountPercent: 0) // 6 > 5
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 300m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.CreateSaleAsync(saleDto));
            Assert.Contains("Insufficient stock", ex.Message);

            // Verify stock was not mutated
            var p = await productRepo.GetByIdAsync(1);
            Assert.Equal(5, p!.CurrentStock);
        }
    }

    [Fact]
    public async Task CreateSale_AccurateInventoryMovementAuditLog()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Grip Tape",
                PurchasePrice = 20m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var saleDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 3, UnitPrice: 50m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 150m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            );

            await saleService.CreateSaleAsync(saleDto);

            var inventoryLogs = await context.Inventories.ToListAsync();
            Assert.Single(inventoryLogs);
            var log = inventoryLogs[0];
            Assert.Equal(10, log.StockBefore);
            Assert.Equal(7, log.StockAfter);
            Assert.Equal(3, log.Quantity);
            Assert.Equal(StockMovementType.StockOut, log.MovementType);
        }
    }

    [Fact]
    public async Task ProcessExchange_ReplacementBelowPurchasePrice_ThrowsInvalidOperationException()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var p1 = new Product { Id = 1, CategoryId = 1, Name = "Item A", PurchasePrice = 20m, SellingPrice = 50m, CurrentStock = 10 };
            var p2 = new Product { Id = 2, CategoryId = 1, Name = "Item B", PurchasePrice = 40m, SellingPrice = 80m, CurrentStock = 10 };
            context.Products.AddRange(p1, p2);
            context.SaveChanges();

            var exchangeRepo = new ExchangeRepository(context);
            var productRepo = new ProductRepository(context);
            var exchangeService = new ExchangeService(exchangeRepo, productRepo, context);

            var exDto = new CreateExchangeDto(
                OriginalSaleItemId: 1,
                OriginalProductId: 1,
                NewProductId: 2,
                CustomerId: null,
                UserId: 1,
                Quantity: 1,
                OriginalUnitPrice: 50m,
                NewUnitPrice: 35m, // Below purchase price 40!
                Notes: "Test exchange"
            );

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => exchangeService.ProcessExchangeAsync(exDto));
            Assert.Contains("cannot be less than purchase price", ex.Message);
        }
    }

    [Fact]
    public async Task ProcessExchange_ReplacementBetweenPurchaseAndSellingPrice_Succeeds()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var p1 = new Product { Id = 1, CategoryId = 1, Name = "Item A", PurchasePrice = 20m, SellingPrice = 50m, CurrentStock = 10 };
            var p2 = new Product { Id = 2, CategoryId = 1, Name = "Item B", PurchasePrice = 40m, SellingPrice = 80m, CurrentStock = 10 };
            context.Products.AddRange(p1, p2);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);
            var createdSale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Buyer", CustomerPhone: null, UserId: 1, SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new CreateSaleItemDto(ProductId: 1, Quantity: 1, UnitPrice: 50m, DiscountPercent: 0) },
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 50m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn, Notes: null, HasReceipt: true));

            var exchangeRepo = new ExchangeRepository(context);
            var exchangeService = new ExchangeService(exchangeRepo, productRepo, context);

            var exDto = new CreateExchangeDto(
                OriginalSaleItemId: createdSale.Items[0].Id,
                OriginalProductId: 1,
                NewProductId: 2,
                CustomerId: null,
                UserId: 1,
                Quantity: 1,
                OriginalUnitPrice: 50m,
                NewUnitPrice: 60m, // Valid: >= PurchasePrice 40 and < SellingPrice 80
                Notes: "Test exchange"
            );

            var result = await exchangeService.ProcessExchangeAsync(exDto);
            Assert.Equal(60m, result.NewUnitPrice);
            Assert.Equal(10m, result.PriceDifference);
        }
    }

    [Fact]
    public async Task InventoryService_AdjustStock_AccurateMovementAndQuantity()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Shuttlecock",
                PurchasePrice = 100m,
                SellingPrice = 150m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var productRepo = new ProductRepository(context);
            var inventoryService = new InventoryService(productRepo, context);

            // Adjust stock from 10 to 14 (+4)
            await inventoryService.AdjustStockAsync(1, 14, "Counted 14 in warehouse", 1);

            var p = await productRepo.GetByIdAsync(1);
            Assert.Equal(14, p!.CurrentStock);

            var logs = await context.Inventories.ToListAsync();
            Assert.Single(logs);
            var log = logs[0];
            Assert.Equal(10, log.StockBefore);
            Assert.Equal(14, log.StockAfter);
            Assert.Equal(4, log.Quantity); // Previously was 0!
            Assert.Equal(StockMovementType.Adjustment, log.MovementType);
        }
    }

    [Fact]
    public async Task CancelSale_AccurateInventoryAuditLog()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "Grip Tape",
                PurchasePrice = 20m,
                SellingPrice = 50m,
                CurrentStock = 10
            };
            context.Products.Add(product);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Customer A",
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 1, Quantity: 2, UnitPrice: 50m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 100m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            ));

            // Cancel sale
            await saleService.CancelSaleAsync(sale.Id);

            var p = await productRepo.GetByIdAsync(1);
            Assert.Equal(10, p!.CurrentStock); // Restored from 8 to 10

            var logs = await context.Inventories.OrderBy(i => i.Id).ToListAsync();
            Assert.Equal(2, logs.Count);

            var cancelLog = logs[1];
            Assert.Equal(8, cancelLog.StockBefore);
            Assert.Equal(10, cancelLog.StockAfter);
            Assert.Equal(2, cancelLog.Quantity);
            Assert.Equal(StockMovementType.StockIn, cancelLog.MovementType);
        }
    }

    [Fact]
    public async Task CreateSale_VariantProduct_WhenParentProductCurrentStockIsZero_SucceedsAndSyncsStock()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 2,
                CategoryId = 1,
                Name = "dumble 2kg fr",
                PurchasePrice = 200m,
                SellingPrice = 300m,
                CurrentStock = 0 // Desynchronized / 0 in parent product!
            };
            var variant = new ProductVariant
            {
                Id = 101,
                ProductId = 2,
                Size = "1x 1ft",
                Color = "Black",
                CurrentStock = 1, // 1 in stock for variant!
                IsActive = true
            };
            context.Products.Add(product);
            context.ProductVariants.Add(variant);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // Sell 1 unit of the variant
            var sale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: null,
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(
                        ProductId: 2,
                        Quantity: 1,
                        UnitPrice: 300m,
                        DiscountPercent: 0,
                        ProductVariantId: 101,
                        SelectedSize: "1x 1ft",
                        SelectedColor: "Black"
                    )
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 300m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            ));

            Assert.NotNull(sale);
            Assert.Single(sale.Items);

            var updatedVariant = await context.ProductVariants.FindAsync(101);
            Assert.Equal(0, updatedVariant!.CurrentStock);

            var updatedProduct = await productRepo.GetByIdAsync(2);
            Assert.Equal(0, updatedProduct!.CurrentStock);
        }
    }

    [Fact]
    public async Task CreateSale_VariantProduct_WhenVariantStockIsInsufficient_Throws()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 3,
                CategoryId = 1,
                Name = "dumble 2kg fr",
                PurchasePrice = 200m,
                SellingPrice = 300m,
                CurrentStock = 5
            };
            var variant = new ProductVariant
            {
                Id = 102,
                ProductId = 3,
                Size = "1x 1ft",
                Color = "Black",
                CurrentStock = 1,
                IsActive = true
            };
            context.Products.Add(product);
            context.ProductVariants.Add(variant);
            context.SaveChanges();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // Request 2 units when only 1 is available
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null,
                CustomerName: null,
                CustomerPhone: null,
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(
                        ProductId: 3,
                        Quantity: 2,
                        UnitPrice: 300m,
                        DiscountPercent: 0,
                        ProductVariantId: 102,
                        SelectedSize: "1x 1ft",
                        SelectedColor: "Black"
                    )
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 600m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true
            )));

            Assert.Contains("Insufficient stock for variant", ex.Message);
        }
    }

    [Fact]
    public async Task UpdateSale_AllowsEditingPreviousPendingAmount_AndRecalculatesTotalsAndBalances()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 10,
                CategoryId = 1,
                Name = "Sports Kit",
                PurchasePrice = 600m,
                SellingPrice = 1000m,
                CurrentStock = 20
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // Create initial sale: SubTotal 1000, PrevPending 0, Paid 1000 => Completed
            var createDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Ali Khan",
                CustomerPhone: "03001112233",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 10, Quantity: 1, UnitPrice: 1000m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 1000m,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true,
                ReturnAmount: 0m,
                PreviousPendingAmount: 0m
            );

            var createdSale = await saleService.CreateSaleAsync(createDto);
            Assert.Equal(1000m, createdSale.TotalAmount);
            Assert.Equal(0m, createdSale.PreviousPendingAmount);
            Assert.Equal(SaleStatus.Completed, createdSale.Status);

            // Now edit receipt: add Previous Pending Amount of 500 PKR
            var updateDto = new UpdateSaleDto(
                SaleId: createdSale.Id,
                CustomerName: "Ali Khan",
                CustomerPhone: "03001112233",
                SalesmanId: null,
                PaymentMethod: PaymentMethod.Cash,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 1000m, // Paid is still 1000
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: createdSale.Items[0].Id,
                        Quantity: 1,
                        UnitPrice: 1000m,
                        DiscountPercent: 0,
                        ProductId: 10
                    )
                },
                Notes: null,
                ReturnAmount: 0m,
                PreviousPendingAmount: 500m
            );

            var updatedSale = await saleService.UpdateSaleAsync(updateDto);

            Assert.Equal(500m, updatedSale.PreviousPendingAmount);
            Assert.Equal(1500m, updatedSale.TotalAmount); // 1000 subtotal + 500 prev pending
            Assert.Equal(1000m, updatedSale.PaidAmount);
            Assert.Equal(500m, updatedSale.PendingAmount); // 1500 - 1000
            Assert.Equal(SaleStatus.Pending, updatedSale.Status); // Status correctly flipped to Pending because 500 is due
        }
    }

    [Fact]
    public async Task UpdateSale_PayLater_EditingPreviousPendingAndDownPayment_SynchronizesPaymentsAndLedger()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var product = new Product
            {
                Id = 20,
                CategoryId = 1,
                Name = "Badminton Racket",
                PurchasePrice = 1200m,
                SellingPrice = 2000m,
                CurrentStock = 15
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            var saleRepo = new SaleRepository(context);
            var productRepo = new ProductRepository(context);
            var customerService = new CustomerService(context);
            var saleService = new SaleService(saleRepo, productRepo, context);

            // 1. Create PayLater sale: SubTotal 2000, PrevPending 300 (Total 2300), Down Payment 500
            var createDto = new CreateSaleDto(
                CustomerId: null,
                CustomerName: "Tariq Sports",
                CustomerPhone: "03219988776",
                UserId: 1,
                SalesmanId: null,
                Items: new List<CreateSaleItemDto>
                {
                    new CreateSaleItemDto(ProductId: 20, Quantity: 1, UnitPrice: 2000m, DiscountPercent: 0)
                },
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 500m,
                PaymentMethod: PaymentMethod.PayLater,
                OrderType: OrderType.WalkIn,
                Notes: null,
                HasReceipt: true,
                ReturnAmount: 0m,
                PreviousPendingAmount: 300m
            );

            var createdSale = await saleService.CreateSaleAsync(createDto);
            Assert.Equal(2300m, createdSale.TotalAmount);
            Assert.Equal(300m, createdSale.PreviousPendingAmount);
            Assert.Equal(500m, createdSale.PaidAmount);
            Assert.Equal(1800m, createdSale.PendingAmount);

            // Check payments record
            var initialPayments = await context.Payments.Where(p => p.SaleId == createdSale.Id).ToListAsync();
            Assert.Single(initialPayments);
            Assert.Equal(500m, initialPayments[0].Amount);

            // 2. Edit receipt: change PreviousPending to 800 and PaidAmount to 1000
            var updateDto = new UpdateSaleDto(
                SaleId: createdSale.Id,
                CustomerName: "Tariq Sports",
                CustomerPhone: "03219988776",
                SalesmanId: null,
                PaymentMethod: PaymentMethod.PayLater,
                OrderType: OrderType.WalkIn,
                DiscountAmount: 0m,
                TaxPercent: 0m,
                PaidAmount: 1000m,
                Items: new List<UpdateSaleItemDto>
                {
                    new UpdateSaleItemDto(
                        Id: createdSale.Items[0].Id,
                        Quantity: 1,
                        UnitPrice: 2000m,
                        DiscountPercent: 0,
                        ProductId: 20
                    )
                },
                Notes: null,
                ReturnAmount: 0m,
                PreviousPendingAmount: 800m
            );

            var updatedSale = await saleService.UpdateSaleAsync(updateDto);

            Assert.Equal(800m, updatedSale.PreviousPendingAmount);
            Assert.Equal(2800m, updatedSale.TotalAmount); // 2000 subtotal + 800 prev pending
            Assert.Equal(1000m, updatedSale.PaidAmount);
            Assert.Equal(1800m, updatedSale.PendingAmount); // 2800 - 1000

            // Verify payment record is updated to 1000 (not duplicated)
            var updatedPayments = await context.Payments.Where(p => p.SaleId == createdSale.Id).ToListAsync();
            Assert.Single(updatedPayments);
            Assert.Equal(1000m, updatedPayments[0].Amount);

            // Verify Customer Ledger is synchronized
            var customer = await context.Customers.FirstOrDefaultAsync(c => c.Phone == "03219988776");
            Assert.NotNull(customer);
            var ledger = await customerService.GetCustomerLedgerAsync(customer.Id);
            Assert.NotNull(ledger);
            Assert.Equal(2800m, ledger.Summary.TotalDebit);
            Assert.Equal(1000m, ledger.Summary.TotalCredit);
            Assert.Equal(1800m, ledger.Summary.CurrentBalance);
        }
    }
}
