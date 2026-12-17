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

public class ExcelProductImportTests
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

    [Fact]
    public void PriceCalculations_TransportAndProfit_MatchExpectedFormula()
    {
        decimal sheetPurchase = 400m;
        decimal transport = 200m;
        decimal profit = 1000m;

        decimal finalPurchase = ExcelProductImportService.CalculateFinalPurchasePrice(sheetPurchase, transport);
        decimal salePrice = ExcelProductImportService.CalculateSalePrice(finalPurchase, profit);

        Assert.Equal(600m, finalPurchase);
        Assert.Equal(1600m, salePrice);
    }

    [Fact]
    public void ParseFile_XlsxTemplateAndCsvValidation_ParsesAndValidatesCorrectly()
    {
        string tempXlsx = Path.Combine(Path.GetTempPath(), $"wwm_import_test_{Guid.NewGuid():N}.xlsx");
        string tempCsv = Path.Combine(Path.GetTempPath(), $"wwm_import_test_{Guid.NewGuid():N}.csv");
        try
        {
            ExcelProductImportService.CreateSampleTemplate(tempXlsx);
            var xlsxRows = ExcelProductImportService.ParseFile(tempXlsx);
            Assert.Equal(2, xlsxRows.Count);
            Assert.True(xlsxRows[0].IsValid);
            Assert.Equal("Classic Leather Jacket", xlsxRows[0].Name);
            Assert.Equal("Jackets", xlsxRows[0].CategoryName);
            Assert.Equal("Pcs", xlsxRows[0].Unit);
            Assert.Equal(400m, xlsxRows[0].SheetPurchasePrice);
            Assert.Equal(15, xlsxRows[0].Stock);
            Assert.Null(xlsxRows[0].Barcode);

            Assert.True(xlsxRows[1].IsValid);
            Assert.Equal("Oxford Formal Shoes", xlsxRows[1].Name);
            Assert.Equal("Pair", xlsxRows[1].Unit);
            Assert.Equal("WWM-SHOE01", xlsxRows[1].Barcode);

            File.WriteAllText(tempCsv,
                "Product Name,Category,Unit,Purchase Price,Stock,Barcode\n" +
                "Denim Jacket,Jackets,Pcs,400,12,\n" +
                ",Shoes,Pair,900,5,WWM-BAD1\n");

            var csvRows = ExcelProductImportService.ParseFile(tempCsv);
            Assert.Equal(2, csvRows.Count);
            Assert.True(csvRows[0].IsValid);
            Assert.Equal(400m, csvRows[0].SheetPurchasePrice);
            Assert.False(csvRows[1].IsValid);
            Assert.Contains("Product Name is required", csvRows[1].ValidationError);
        }
        finally
        {
            if (File.Exists(tempXlsx)) File.Delete(tempXlsx);
            if (File.Exists(tempCsv)) File.Delete(tempCsv);
        }
    }

    [Fact]
    public async Task BulkImportProductsAsync_AppliesTransportAndProfit_LogsStock_AndEnforcesNewPurchaseFloor()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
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
            var category = new Category { Name = "Jackets", IsActive = true };
            context.Users.Add(user);
            context.Categories.Add(category);
            await context.SaveChangesAsync();

            var productRepo = new ProductRepository(context);
            var categoryRepo = new CategoryRepository(context);
            var productService = new ProductService(productRepo, categoryRepo, null, context);

            var rows = new List<ExcelProductImportRow>
            {
                new()
                {
                    RowNumber = 2,
                    Name = "Winter Bomber Jacket",
                    CategoryName = "Jackets",
                    Unit = "Pcs",
                    SheetPurchasePrice = 400m,
                    Stock = 10,
                    Barcode = null
                },
                new()
                {
                    RowNumber = 3,
                    Name = "Leather Loafers",
                    CategoryName = "New Shoes", // Should auto-create category
                    Unit = "Pair",
                    SheetPurchasePrice = 1000m,
                    Stock = 5,
                    Barcode = "WWM-LOAF01"
                }
            };

            var result = await productService.BulkImportProductsAsync(new BulkImportProductRequest(
                Rows: rows,
                TransportChargesPerUnit: 200m,
                ProfitPerUnit: 1000m,
                UseCalculatedSalePrice: true,
                DuplicateMode: BulkImportDuplicateMode.SkipDuplicates,
                CreateMissingCategories: true,
                FallbackCategoryId: category.Id,
                UserId: null
            ));

            Assert.Equal(2, result.InsertedCount);
            Assert.Equal(0, result.UpdatedCount);
            Assert.Equal(0, result.SkippedCount);
            Assert.Equal(1, result.CreatedCategoriesCount);

            var jacket = (await productRepo.SearchAsync("Winter Bomber Jacket")).First();
            Assert.Equal(600m, jacket.PurchasePrice); // 400 + 200
            Assert.Equal(1600m, jacket.SellingPrice); // 600 + 1000
            Assert.Equal(10, jacket.CurrentStock);
            Assert.StartsWith("WWM-", jacket.Barcode);

            var loafers = await productRepo.GetByBarcodeAsync("WWM-LOAF01");
            Assert.NotNull(loafers);
            Assert.Equal(1200m, loafers!.PurchasePrice); // 1000 + 200
            Assert.Equal(2200m, loafers.SellingPrice);  // 1200 + 1000
            Assert.Equal("Pair", loafers.Unit);

            var movements = await context.Inventories.Where(i => i.ProductId == jacket.Id).ToListAsync();
            Assert.Single(movements);
            Assert.Equal(StockMovementType.StockIn, movements[0].MovementType);
            Assert.Equal(10, movements[0].Quantity);

            // Verify SaleService enforces landed PurchasePrice (600) as minimum floor
            var saleService = new SaleService(new SaleRepository(context), productRepo, context);
            await Assert.ThrowsAsync<InvalidOperationException>(() => saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Walk-in", CustomerPhone: null, UserId: 1, SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new(jacket.Id, 1, 550m, 0m) }, // Below 600 landed purchase price
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 550m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn, Notes: null, HasReceipt: true)));

            var validSale = await saleService.CreateSaleAsync(new CreateSaleDto(
                CustomerId: null, CustomerName: "Walk-in", CustomerPhone: null, UserId: 1, SalesmanId: null,
                Items: new List<CreateSaleItemDto> { new(jacket.Id, 1, 1200m, 0m) }, // Between 600 and 1600
                DiscountAmount: 0m, TaxPercent: 0m, PaidAmount: 1200m,
                PaymentMethod: PaymentMethod.Cash, OrderType: OrderType.WalkIn, Notes: null, HasReceipt: true));
            Assert.Equal(1200m, validSale.TotalAmount);
        }
    }

    [Fact]
    public async Task BulkImportProductsAsync_DuplicateUpdateMode_UpdatesPricesAndAddsStock()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var category = new Category { Name = "Polo Shirt", IsActive = true };
            context.Categories.Add(category);
            await context.SaveChangesAsync();

            var existing = new Product
            {
                Name = "Classic Polo",
                CategoryId = category.Id,
                Barcode = "WWM-POLO01",
                PurchasePrice = 300m,
                SellingPrice = 800m,
                CurrentStock = 4,
                Unit = "Pcs",
                IsActive = true
            };
            context.Products.Add(existing);
            await context.SaveChangesAsync();

            var productRepo = new ProductRepository(context);
            var productService = new ProductService(productRepo, new CategoryRepository(context), null, context);

            var result = await productService.BulkImportProductsAsync(new BulkImportProductRequest(
                Rows: new List<ExcelProductImportRow>
                {
                    new()
                    {
                        RowNumber = 2,
                        Name = "Classic Polo",
                        CategoryName = "Polo Shirt",
                        Unit = "Pcs",
                        SheetPurchasePrice = 400m,
                        Stock = 6,
                        Barcode = "WWM-POLO01"
                    }
                },
                TransportChargesPerUnit: 200m,
                ProfitPerUnit: 1000m,
                UseCalculatedSalePrice: true,
                DuplicateMode: BulkImportDuplicateMode.UpdatePriceAndAddStock,
                CreateMissingCategories: false,
                FallbackCategoryId: category.Id,
                UserId: null
            ));

            Assert.Equal(0, result.InsertedCount);
            Assert.Equal(1, result.UpdatedCount);

            var updated = await productRepo.GetByIdAsync(existing.Id);
            Assert.NotNull(updated);
            Assert.Equal(600m, updated!.PurchasePrice);
            Assert.Equal(1600m, updated.SellingPrice);
            Assert.Equal(10, updated.CurrentStock); // 4 + 6

            var movement = await context.Inventories.FirstAsync(i => i.ProductId == existing.Id);
            Assert.Equal(4, movement.StockBefore);
            Assert.Equal(10, movement.StockAfter);
            Assert.Equal(6, movement.Quantity);
        }
    }

    [Fact]
    public void ParseFile_RealStockPurchaseBillsSummaryIfPresent_DetectsAllBillsDataAndRows()
    {
        const string path = @"C:\Users\QS\Downloads\Stock_Purchase_Bills_Summary.xlsx";
        if (!File.Exists(path))
            return;

        string? bestSheet = ExcelProductImportService.DetectBestWorksheetName(path);
        Assert.Equal("All_Bills_Data", bestSheet);

        var rows = ExcelProductImportService.ParseFile(path);
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.True(r.IsValid, $"Row {r.RowNumber} invalid: {r.ValidationError}"));
        Assert.Contains(rows, r => r.Name == "K88" && r.SheetPurchasePrice == 4700m && r.Stock == 12);
    }

    [Fact]
    public async Task DuplicateRowsInSheet_SamePriceMergesStock_DifferentPriceCreatesSeparateProducts()
    {
        string tempCsv = Path.Combine(Path.GetTempPath(), $"wwm_dup_price_{Guid.NewGuid():N}.csv");
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            try
            {
                File.WriteAllText(tempCsv,
                    "Product Name,Category,Unit,Purchase Price,Stock\n" +
                    "k1,Jackets,Pcs,200,3\n" +
                    "k1,Jackets,Pcs,200,4\n" +
                    "k1,Jackets,Pcs,250,5\n");

                var parsed = ExcelProductImportService.ParseFile(tempCsv);
                Assert.Equal(2, parsed.Count);

                var mergedSamePrice = parsed.First(r => r.SheetPurchasePrice == 200m);
                Assert.Equal("k1", mergedSamePrice.Name);
                Assert.Equal(7, mergedSamePrice.Stock);
                Assert.Equal(2, mergedSamePrice.MergedCount);

                var diffPrice = parsed.First(r => r.SheetPurchasePrice == 250m);
                Assert.Equal("k1", diffPrice.Name);
                Assert.Equal(5, diffPrice.Stock);
                Assert.Equal(1, diffPrice.MergedCount);

                var category = new Category { Name = "Jackets", IsActive = true };
                context.Categories.Add(category);
                await context.SaveChangesAsync();

                var productRepo = new ProductRepository(context);
                var productService = new ProductService(productRepo, new CategoryRepository(context), null, context);

                var result = await productService.BulkImportProductsAsync(new BulkImportProductRequest(
                    Rows: parsed,
                    TransportChargesPerUnit: 0m,
                    ProfitPerUnit: 100m,
                    UseCalculatedSalePrice: true,
                    DuplicateMode: BulkImportDuplicateMode.SkipDuplicates,
                    CreateMissingCategories: false,
                    FallbackCategoryId: category.Id,
                    UserId: null));

                Assert.Equal(2, result.InsertedCount);

                var allK1 = (await productRepo.SearchAsync("k1")).OrderBy(p => p.PurchasePrice).ToList();
                Assert.Equal(2, allK1.Count);
                Assert.Equal(200m, allK1[0].PurchasePrice);
                Assert.Equal(7, allK1[0].CurrentStock);
                Assert.Equal(250m, allK1[1].PurchasePrice);
                Assert.Equal(5, allK1[1].CurrentStock);
            }
            finally
            {
                if (File.Exists(tempCsv)) File.Delete(tempCsv);
            }
        }
    }
}
