using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.Services;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Xunit;

namespace POSBilling.Tests;

public class DatabaseRepairTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public DatabaseRepairTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
    }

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
    public async Task InMemoryRepair_RepairsCorruptedSaleItems_AndPreservesValidRecords()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var category = new Category { Id = 1, Name = "Apparel" };
            context.Categories.Add(category);

            var p1 = new Product
            {
                Id = 1,
                CategoryId = 1,
                Name = "KIDS TRINDA TRACK SUIT",
                PurchasePrice = 950m,
                SellingPrice = 1100m,
                Unit = "Box",
                CurrentStock = 100
            };
            var p2 = new Product
            {
                Id = 2,
                CategoryId = 1,
                Name = "Cricket Bat",
                PurchasePrice = 500m,
                SellingPrice = 800m,
                Unit = "Pcs",
                CurrentStock = 50
            };
            context.Products.AddRange(p1, p2);

            var sale = new Sale
            {
                Id = 1,
                InvoiceNumber = "INV-001",
                SaleDate = DateTime.Now,
                SubTotal = 36200m,
                TotalAmount = 36200m,
                PaidAmount = 36200m
            };
            context.Sales.Add(sale);

            // Item 1: Corrupted by double-multiplier (UnitCost was 950 * 30 = 28500, TotalCost was 28500 * 30 = 855000)
            var corruptedItem = new SaleItem
            {
                Id = 1,
                SaleId = 1,
                ProductId = 1,
                Quantity = 30,
                UnitPrice = 1100m,
                TotalPrice = 33000m,
                UnitCost = 28500m,
                TotalCost = 855000m,
                SelectedSize = "30x blue black green 24\\36box"
            };

            // Item 2: Normal valid item
            var normalItem = new SaleItem
            {
                Id = 2,
                SaleId = 1,
                ProductId = 2,
                Quantity = 4,
                UnitPrice = 800m,
                TotalPrice = 3200m,
                UnitCost = 500m,
                TotalCost = 2000m
            };

            // Item 3: Outsourced item (should NEVER be modified by auto-repair)
            var outsourcedItem = new SaleItem
            {
                Id = 3,
                SaleId = 1,
                ProductId = null,
                IsOutsourced = true,
                Quantity = 1,
                UnitPrice = 2000m,
                TotalPrice = 2000m,
                UnitCost = 1500m,
                TotalCost = 1500m
            };

            context.SaleItems.AddRange(corruptedItem, normalItem, outsourcedItem);
            await context.SaveChangesAsync();

            // Run Repair
            var report = await DatabaseRepairService.RepairHistoricalCorruptedCostsAsync(context);

            Assert.True(report.Success);
            Assert.Equal(1, report.RepairedCount);
            Assert.Equal(855000m - 28500m, report.TotalCostDifferenceRepaired);

            // Reload and verify items
            var reloadedCorrupted = await context.SaleItems.FindAsync(1);
            Assert.NotNull(reloadedCorrupted);
            Assert.Equal(950m, reloadedCorrupted.UnitCost);
            Assert.Equal(28500m, reloadedCorrupted.TotalCost);

            var reloadedNormal = await context.SaleItems.FindAsync(2);
            Assert.NotNull(reloadedNormal);
            Assert.Equal(500m, reloadedNormal.UnitCost);
            Assert.Equal(2000m, reloadedNormal.TotalCost);

            var reloadedOutsourced = await context.SaleItems.FindAsync(3);
            Assert.NotNull(reloadedOutsourced);
            Assert.Equal(1500m, reloadedOutsourced.UnitCost);
            Assert.Equal(1500m, reloadedOutsourced.TotalCost);
        }
    }

    [Fact]
    public async Task ClientExtractedDatabase_HealsClientCorruptions_AndReversesNegativeMargin()
    {
        string clientDbPath = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../TEST/extracted_db/POSBilling.db"));
        if (!File.Exists(clientDbPath))
        {
            // If running in a directory where TEST isn't at relative path, try direct workspace path
            clientDbPath = @"c:\Users\QS\Downloads\Client Projects\POS-Sport\TEST\extracted_db\POSBilling.db";
        }

        if (!File.Exists(clientDbPath))
        {
            return; // Skip if database is not present in local test environment
        }

        var options = new DbContextOptionsBuilder<POSBillingDbContext>()
            .UseSqlite($"Data Source={clientDbPath}")
            .Options;

        using var db = new POSBillingDbContext(options);

        // Run self-healing database repair on the client database (idempotent if already repaired)
        var report = await DatabaseRepairService.RepairHistoricalCorruptedCostsAsync(db);
        await DatabaseRepairService.RepairPaymentSynchronizationAsync(db);

        Assert.True(report.Success);
        Assert.True(report.TotalItemsScanned > 0, "Expected items to be scanned in the client database.");

        // Calculate Nov 22 gross margin on the repaired client database
        var targetDate = new DateTime(2026, 11, 22);
        var nov22Sales = await db.Sales
            .Include(s => s.SaleItems)
            .Where(s => s.SaleDate.Date == targetDate.Date)
            .ToListAsync();

        decimal grossRevenue = nov22Sales.Sum(s => s.TotalAmount);
        decimal totalCost = nov22Sales.SelectMany(s => s.SaleItems).Sum(i => i.TotalCost);
        decimal grossMargin = grossRevenue - totalCost;

        _output.WriteLine($"Client DB Repair Report: Scanned={report.TotalItemsScanned}, Repaired={report.RepairedCount}, CostDiffCorrected={report.TotalCostDifferenceRepaired:N2} PKR");
        _output.WriteLine($"Nov 22 Repaired Metrics: Revenue={grossRevenue:N2} PKR, Cost={totalCost:N2} PKR, GrossMargin={grossMargin:N2} PKR");

        // Profit must now be POSITIVE (> PKR 50,000) instead of -PKR 778,846!
        Assert.True(grossMargin > 0, $"Repaired Nov 22 Gross Margin should be positive, but was: {grossMargin}");
        Assert.True(grossMargin > 50000m, $"Repaired Nov 22 Gross Margin expected > 50,000 PKR, got: {grossMargin}");

        // Now checkpoint SQLite and package the repaired backup archive (.posbak)
        SqliteConnection.ClearAllPools();
        string testDir = Path.GetDirectoryName(Path.GetDirectoryName(clientDbPath)!)!;
        string repairedBackupPath = Path.Combine(testDir, "ZS-POS_Manual_20261122_200807_REPAIRED.posbak");

        if (File.Exists(repairedBackupPath))
        {
            File.Delete(repairedBackupPath);
        }

        string tempPackageDir = Path.Combine(Path.GetTempPath(), $"RepairedBackup_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempPackageDir);
        try
        {
            // Copy repaired db
            File.Copy(clientDbPath, Path.Combine(tempPackageDir, "POSBilling.db"), true);

            // Copy ProductImages if exists in original backup or extracted folder
            string extractedImages = Path.Combine(Path.GetDirectoryName(clientDbPath)!, "ProductImages");
            if (Directory.Exists(extractedImages))
            {
                string destImages = Path.Combine(tempPackageDir, "ProductImages");
                Directory.CreateDirectory(destImages);
                foreach (var file in Directory.GetFiles(extractedImages))
                {
                    File.Copy(file, Path.Combine(destImages, Path.GetFileName(file)), true);
                }
            }
            else
            {
                Directory.CreateDirectory(Path.Combine(tempPackageDir, "ProductImages"));
            }

            ZipFile.CreateFromDirectory(tempPackageDir, repairedBackupPath, CompressionLevel.Optimal, false);
        }
        finally
        {
            try { Directory.Delete(tempPackageDir, true); } catch { }
        }

        Assert.True(File.Exists(repairedBackupPath), "Repaired backup file was created successfully.");
    }
}
