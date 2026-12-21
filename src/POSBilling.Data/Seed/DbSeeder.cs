using POSBilling.Common.Enums;
using POSBilling.Common.Utilities;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Seed;

/// <summary>Seeds the database with default admin user, sample categories and settings.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(POSBillingDbContext context)
    {
        await context.Database.MigrateAsync();

        // Safely add ProductVariants and SaleItems variant columns if running on an existing database
        try { await context.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS ProductVariants (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProductId INTEGER NOT NULL, Size TEXT NULL, Color TEXT NULL, Sku TEXT NULL, CurrentStock INTEGER NOT NULL DEFAULT 0, MinimumStock INTEGER NOT NULL DEFAULT 2, AdditionalPrice TEXT NULL, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL, CONSTRAINT FK_ProductVariants_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE);"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_ProductVariants_ProductId ON ProductVariants (ProductId);"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Products ADD COLUMN Unit TEXT NOT NULL DEFAULT 'Pcs';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN ProductVariantId INTEGER NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN SelectedSize TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN SelectedColor TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN UnitCost TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN TotalCost TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE ProductVariants ADD COLUMN PurchasePrice TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Users ADD COLUMN AllowedTabs TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Salesmen ADD COLUMN CommissionBasis INTEGER NOT NULL DEFAULT 0;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Salesmen ADD COLUMN MonthlySalary TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS SalesmanLedgerEntries (Id INTEGER PRIMARY KEY AUTOINCREMENT, SalesmanId INTEGER NOT NULL, EntryDate TEXT NOT NULL, EntryType INTEGER NOT NULL, Amount TEXT NOT NULL DEFAULT '0', Notes TEXT NULL, ExpenseId INTEGER NULL, CreatedByUserId INTEGER NULL, CreatedAt TEXT NOT NULL, CONSTRAINT FK_SalesmanLedgerEntries_Salesmen_SalesmanId FOREIGN KEY (SalesmanId) REFERENCES Salesmen (Id) ON DELETE RESTRICT, CONSTRAINT FK_SalesmanLedgerEntries_Expenses_ExpenseId FOREIGN KEY (ExpenseId) REFERENCES Expenses (Id) ON DELETE SET NULL);"); } catch {}

        // Safely add new Supplier columns if running on an existing database
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Suppliers ADD COLUMN SupplierOf TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Suppliers ADD COLUMN TotalAmount TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Suppliers ADD COLUMN TotalPaidAmount TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Suppliers ADD COLUMN TotalPendingAmount TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Suppliers ADD COLUMN DueDate TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Suppliers ADD COLUMN DueDateAlertDays INTEGER NOT NULL DEFAULT 2;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS SupplierHistories (Id INTEGER PRIMARY KEY AUTOINCREMENT, SupplierId INTEGER NOT NULL, SupplierName TEXT NOT NULL, SupplierOf TEXT NULL, Phone TEXT NULL, TotalAmount TEXT NOT NULL DEFAULT '0', ClearedAmount TEXT NOT NULL DEFAULT '0', RemainingAmount TEXT NOT NULL DEFAULT '0', TotalPaidAmount TEXT NOT NULL DEFAULT '0', ReceivedBy TEXT NULL, ClearedAt TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Cleared');"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SupplierHistories ADD COLUMN TotalAmount TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SupplierHistories ADD COLUMN RemainingAmount TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SupplierHistories ADD COLUMN ReceivedBy TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("UPDATE Suppliers SET TotalAmount = CAST(TotalPaidAmount AS REAL) + CAST(TotalPendingAmount AS REAL) WHERE (TotalAmount = '0' OR TotalAmount IS NULL) AND (TotalPaidAmount > 0 OR TotalPendingAmount > 0);"); } catch {}

        // Safely add Expense adjustment columns and clean up any placeholder adjustment records
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Expenses ADD COLUMN IsAdjusted INTEGER NOT NULL DEFAULT 0;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Expenses ADD COLUMN AdjustedFrom TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Expenses ADD COLUMN AdjustedAt TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("DELETE FROM Expenses WHERE Description LIKE '[SALES ADJUSTMENT]%';"); } catch {}

        // Fix legacy completed cash/card sales that had 0 stored in PaidAmount
        try { await context.Database.ExecuteSqlRawAsync("UPDATE Sales SET PaidAmount = TotalAmount WHERE Status = 1 AND PaymentMethod != 4 AND (PaidAmount = '0' OR PaidAmount = 0 OR PaidAmount IS NULL);"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Sales ADD COLUMN IsDismissedFromPendingHistory INTEGER NOT NULL DEFAULT 0;"); } catch {}

        // Safely add Outsource, Return & PreviousPendingAmount columns to Sales and SaleItems if running on an existing database
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Sales ADD COLUMN ReturnAmount TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Sales ADD COLUMN PreviousPendingAmount TEXT NOT NULL DEFAULT '0';"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Sales ADD COLUMN IsOutsourced INTEGER NOT NULL DEFAULT 0;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE Sales ADD COLUMN HasPendingOutsourceCost INTEGER NOT NULL DEFAULT 0;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN WarrantyDays INTEGER NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN WarrantyExpiresAt TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN IsOutsourced INTEGER NOT NULL DEFAULT 0;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN OutsourceItemName TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN OutsourceSupplier TEXT NULL;"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("ALTER TABLE SaleItems ADD COLUMN IsCostSettled INTEGER NOT NULL DEFAULT 0;"); } catch {}

        // Safely migrate SaleItems to allow NULL ProductId (for Outsource items) in existing SQLite database
        try
        {
            using var conn = context.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            bool productIdIsNotNull = false;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(SaleItems);";
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var colName = reader["name"]?.ToString();
                    var notNull = reader["notnull"]?.ToString();
                    if (string.Equals(colName, "ProductId", StringComparison.OrdinalIgnoreCase) && notNull == "1")
                    {
                        productIdIsNotNull = true;
                        break;
                    }
                }
            }

            if (productIdIsNotNull)
            {
                await context.Database.ExecuteSqlRawAsync(@"
                    PRAGMA foreign_keys=OFF;
                    CREATE TABLE SaleItems_temp (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        SaleId INTEGER NOT NULL,
                        ProductId INTEGER NULL,
                        Quantity INTEGER NOT NULL,
                        UnitPrice TEXT NOT NULL,
                        DiscountPercent TEXT NOT NULL,
                        TotalPrice TEXT NOT NULL,
                        ProductVariantId INTEGER NULL,
                        SelectedSize TEXT NULL,
                        SelectedColor TEXT NULL,
                        UnitCost TEXT NOT NULL DEFAULT '0',
                        TotalCost TEXT NOT NULL DEFAULT '0',
                        WarrantyDays INTEGER NULL,
                        WarrantyExpiresAt TEXT NULL,
                        IsOutsourced INTEGER NOT NULL DEFAULT 0,
                        OutsourceItemName TEXT NULL,
                        OutsourceSupplier TEXT NULL,
                        IsCostSettled INTEGER NOT NULL DEFAULT 0,
                        CONSTRAINT FK_SaleItems_Sales_SaleId FOREIGN KEY (SaleId) REFERENCES Sales (Id) ON DELETE CASCADE,
                        CONSTRAINT FK_SaleItems_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE,
                        CONSTRAINT FK_SaleItems_ProductVariants_ProductVariantId FOREIGN KEY (ProductVariantId) REFERENCES ProductVariants (Id) ON DELETE SET NULL
                    );
                    INSERT INTO SaleItems_temp (Id, SaleId, ProductId, Quantity, UnitPrice, DiscountPercent, TotalPrice, ProductVariantId, SelectedSize, SelectedColor, UnitCost, TotalCost, WarrantyDays, WarrantyExpiresAt, IsOutsourced, OutsourceItemName, OutsourceSupplier, IsCostSettled)
                    SELECT Id, SaleId, ProductId, Quantity, UnitPrice, DiscountPercent, TotalPrice, ProductVariantId, SelectedSize, SelectedColor, UnitCost, TotalCost, WarrantyDays, WarrantyExpiresAt, IsOutsourced, OutsourceItemName, OutsourceSupplier, IsCostSettled FROM SaleItems;
                    DROP TABLE SaleItems;
                    ALTER TABLE SaleItems_temp RENAME TO SaleItems;
                    CREATE INDEX IF NOT EXISTS IX_SaleItems_SaleId ON SaleItems (SaleId);
                    CREATE INDEX IF NOT EXISTS IX_SaleItems_ProductId ON SaleItems (ProductId);
                    CREATE INDEX IF NOT EXISTS IX_SaleItems_ProductVariantId ON SaleItems (ProductVariantId);
                    PRAGMA foreign_keys=ON;
                ");
            }
        }
        catch {}

        // Safely add Supply Shipments, Items, History Logs, and Product Aliases tables
        try
        {
            await context.Database.ExecuteSqlRawAsync(@"
                CREATE TABLE IF NOT EXISTS SupplyShipments (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Type INTEGER NOT NULL DEFAULT 1,
                    InvoiceNumber TEXT NOT NULL,
                    PartyName TEXT NOT NULL,
                    ContactPhone TEXT NULL,
                    CountryOrPort TEXT NULL,
                    OrderDate TEXT NOT NULL,
                    DueDate TEXT NULL,
                    SubTotal TEXT NOT NULL DEFAULT '0',
                    DiscountAmount TEXT NOT NULL DEFAULT '0',
                    TaxAmount TEXT NOT NULL DEFAULT '0',
                    TotalAmount TEXT NOT NULL DEFAULT '0',
                    PaidAmount TEXT NOT NULL DEFAULT '0',
                    RemainingAmount TEXT NOT NULL DEFAULT '0',
                    PaymentStatus INTEGER NOT NULL DEFAULT 1,
                    ShipmentStatus INTEGER NOT NULL DEFAULT 5,
                    Notes TEXT NULL,
                    AlertThresholdDays INTEGER NOT NULL DEFAULT 3,
                    CreatedBy TEXT NULL,
                    CreatedAt TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS IX_SupplyShipments_InvoiceNumber ON SupplyShipments (InvoiceNumber);
                CREATE INDEX IF NOT EXISTS IX_SupplyShipments_Type ON SupplyShipments (Type);
                CREATE INDEX IF NOT EXISTS IX_SupplyShipments_PartyName ON SupplyShipments (PartyName);

                CREATE TABLE IF NOT EXISTS SupplyShipmentItems (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    SupplyShipmentId INTEGER NOT NULL,
                    ProductId INTEGER NOT NULL,
                    ProductName TEXT NOT NULL,
                    ProductVariantId INTEGER NULL,
                    SelectedSize TEXT NULL,
                    SelectedColor TEXT NULL,
                    Quantity INTEGER NOT NULL DEFAULT 1,
                    UnitPrice TEXT NOT NULL DEFAULT '0',
                    TotalPrice TEXT NOT NULL DEFAULT '0',
                    CONSTRAINT FK_SupplyShipmentItems_SupplyShipments_SupplyShipmentId FOREIGN KEY (SupplyShipmentId) REFERENCES SupplyShipments (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_SupplyShipmentItems_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_SupplyShipmentItems_ProductVariants_ProductVariantId FOREIGN KEY (ProductVariantId) REFERENCES ProductVariants (Id) ON DELETE SET NULL
                );
                CREATE INDEX IF NOT EXISTS IX_SupplyShipmentItems_SupplyShipmentId ON SupplyShipmentItems (SupplyShipmentId);
                CREATE INDEX IF NOT EXISTS IX_SupplyShipmentItems_ProductId ON SupplyShipmentItems (ProductId);

                CREATE TABLE IF NOT EXISTS SupplyHistoryLogs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    SupplyShipmentId INTEGER NOT NULL,
                    Type INTEGER NOT NULL DEFAULT 1,
                    InvoiceNumber TEXT NOT NULL,
                    PartyName TEXT NOT NULL,
                    TotalAmount TEXT NOT NULL DEFAULT '0',
                    PaidAmount TEXT NOT NULL DEFAULT '0',
                    RemainingAmount TEXT NOT NULL DEFAULT '0',
                    Status TEXT NOT NULL DEFAULT 'Logged',
                    HandledBy TEXT NULL,
                    Notes TEXT NULL,
                    LoggedAt TEXT NOT NULL,
                    CONSTRAINT FK_SupplyHistoryLogs_SupplyShipments_SupplyShipmentId FOREIGN KEY (SupplyShipmentId) REFERENCES SupplyShipments (Id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_SupplyHistoryLogs_SupplyShipmentId ON SupplyHistoryLogs (SupplyShipmentId);

                CREATE TABLE IF NOT EXISTS ProductAliases (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ProductId INTEGER NOT NULL,
                    AliasText TEXT NOT NULL,
                    SupplierId INTEGER NULL,
                    CreatedAt TEXT NOT NULL,
                    CONSTRAINT FK_ProductAliases_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_ProductAliases_Suppliers_SupplierId FOREIGN KEY (SupplierId) REFERENCES Suppliers (Id) ON DELETE SET NULL
                );
                CREATE INDEX IF NOT EXISTS IX_ProductAliases_ProductId ON ProductAliases (ProductId);
                CREATE INDEX IF NOT EXISTS IX_ProductAliases_AliasText ON ProductAliases (AliasText);
            ");
        }
        catch {}

        // Seed default admin user
        if (!await context.Users.AnyAsync())
        {
            context.Users.Add(new User
            {
                Username = "admin",
                PasswordHash = PasswordHelper.HashPassword("admin123"),
                FullName = "System Administrator",
                Role = UserRole.Owner,
                IsActive = true,
                CreatedAt = DateTime.Now
            });
        }

        // Ensure Men's Wear categories exist (both fresh and existing databases)
        var mensWearCategories = new[]
        {
            new Category { Name = "Jackets",               Description = "Men's jackets, winter coats, and outerwear" },
            new Category { Name = "Casual Shirts",         Description = "Men's casual shirts and button-downs" },
            new Category { Name = "Formal Shirts",         Description = "Men's formal dress shirts" },
            new Category { Name = "Polo Shirts",           Description = "Men's polo and collared t-shirts" },
            new Category { Name = "Shoes",                 Description = "Men's formal, casual, and loafer footwear" },
            new Category { Name = "T-Shirts",              Description = "Men's round-neck and graphic t-shirts" },
            new Category { Name = "Trousers & Jeans",      Description = "Men's chinos, dress pants, and denim jeans" },
            new Category { Name = "Hoodies & Sweatshirts", Description = "Men's hoodies, pullovers, and fleece wear" },
            new Category { Name = "Accessories",           Description = "Belts, wallets, caps, socks, and men's accessories" }
        };

        var sportsKeywords = new[]
        {
            "cricket", "football", "soccer", "basketball", "badminton",
            "sport", "fitness", "gym", "swimming", "accessories & bags"
        };

        var existingCategories = await context.Categories.ToListAsync();
        foreach (var existingCat in existingCategories)
        {
            if (sportsKeywords.Any(k => existingCat.Name.Contains(k, StringComparison.OrdinalIgnoreCase)))
            {
                bool hasProducts = await context.Products.AnyAsync(p => p.CategoryId == existingCat.Id);
                if (!hasProducts)
                    context.Categories.Remove(existingCat);
                else
                    existingCat.IsActive = false;
            }
        }

        var existingCategoryNames = existingCategories
            .Where(c => !sportsKeywords.Any(k => c.Name.Contains(k, StringComparison.OrdinalIgnoreCase)))
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var cat in mensWearCategories)
        {
            if (!existingCategoryNames.Contains(cat.Name))
            {
                context.Categories.Add(cat);
                existingCategoryNames.Add(cat.Name);
            }
        }

        // Seed default brands
        if (!await context.Brands.AnyAsync())
        {
            context.Brands.AddRange(
                new Brand { Name = "Nike",         Country = "USA",     Description = "Global leader in athletic footwear and apparel" },
                new Brand { Name = "Adidas",       Country = "Germany", Description = "Premium sportswear and equipment brand" },
                new Brand { Name = "Under Armour", Country = "USA",     Description = "Performance athletic wear and gear" },
                new Brand { Name = "Puma",         Country = "Germany", Description = "Sportswear, footwear, and accessories" },
                new Brand { Name = "Reebok",       Country = "USA",     Description = "Fitness and lifestyle athletic brand" },
                new Brand { Name = "Asics",        Country = "Japan",   Description = "High-performance running and sports shoes" },
                new Brand { Name = "New Balance",  Country = "USA",     Description = "Performance running and training gear" },
                new Brand { Name = "Lotto",        Country = "Italy",   Description = "Football and sports equipment brand" },
                new Brand { Name = "Wilson",       Country = "USA",     Description = "Racket sports and team sports equipment" },
                new Brand { Name = "Yonex",        Country = "Japan",   Description = "World-class badminton and tennis equipment" },
                new Brand { Name = "Unbranded",    Country = null,      Description = "Generic / local brand products" }
            );
        }


        // Safely add UnitsOfMeasure table if running on an existing database
        try { await context.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS UnitsOfMeasure (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Symbol TEXT NULL, Description TEXT NULL, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL);"); } catch {}
        try { await context.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_UnitsOfMeasure_Name ON UnitsOfMeasure (Name);"); } catch {}

        // Ensure only Pieces (Pcs) and Pair (Pair) are active units of measurement
        var existingUnits = await context.UnitsOfMeasure.ToListAsync();
        bool hasPcs = false;
        bool hasPair = false;

        foreach (var u in existingUnits)
        {
            var sym = (u.Symbol ?? u.Name).Trim();
            if (string.Equals(sym, "Pcs", StringComparison.OrdinalIgnoreCase) || string.Equals(u.Name, "Pieces", StringComparison.OrdinalIgnoreCase))
            {
                u.IsActive = true;
                hasPcs = true;
            }
            else if (string.Equals(sym, "Pair", StringComparison.OrdinalIgnoreCase) || string.Equals(u.Name, "Pair", StringComparison.OrdinalIgnoreCase))
            {
                u.IsActive = true;
                hasPair = true;
            }
            else
            {
                u.IsActive = false;
            }
        }

        if (!hasPcs)
        {
            context.UnitsOfMeasure.Add(new UnitOfMeasure { Name = "Pieces", Symbol = "Pcs", Description = "Individual items (e.g. Jackets, shirts, polos)", IsActive = true });
        }
        if (!hasPair)
        {
            context.UnitsOfMeasure.Add(new UnitOfMeasure { Name = "Pair", Symbol = "Pair", Description = "Pair items (e.g. Shoes, socks, gloves)", IsActive = true });
        }

        // Seed default settings
        if (!await context.Settings.AnyAsync())
        {
            context.Settings.AddRange(
                new Setting { Key = "BusinessName", Value = "Walk & Wear Mall", Description = "Business name" },
                new Setting { Key = "BusinessPhone", Value = "", Description = "Contact phone" },
                new Setting { Key = "BusinessAddress", Value = "", Description = "Business address" },
                new Setting { Key = "Currency", Value = "PKR", Description = "Currency symbol" },
                new Setting { Key = "TaxPercent", Value = "0", Description = "Default tax %" },
                new Setting { Key = "ReceiptHeader", Value = "Thank you for shopping!", Description = "Receipt header" },
                new Setting { Key = "ReceiptFooter", Value = "Please come again", Description = "Receipt footer" }
            );
        }
        else
        {
            // Migrate legacy default business names to Walk & Wear Mall
            try
            {
                await context.Database.ExecuteSqlRawAsync(
                    "UPDATE Settings SET Value = 'Walk & Wear Mall' WHERE Key = 'BusinessName' AND (Value LIKE '%Zahid Shah%' OR Value LIKE 'HS %' COLLATE NOCASE OR Value LIKE '%Fitness%Sports%' COLLATE NOCASE OR Value = 'POS-Billing Store' OR Value = '');");
            }
            catch { }
        }

        // Migrate existing external product image paths into internal ProductImages folder
        try
        {
            var imagesDir = POSBilling.Common.Helpers.AppPathHelper.GetProductImagesDirectory();
            var productsWithImages = await context.Products
                .Where(p => !string.IsNullOrEmpty(p.ImagePath))
                .ToListAsync();

            bool anyMigrated = false;
            foreach (var prod in productsWithImages)
            {
                if (string.IsNullOrWhiteSpace(prod.ImagePath)) continue;

                var fileNameOnly = Path.GetFileName(prod.ImagePath);
                var targetFile = Path.Combine(imagesDir, fileNameOnly);

                // Already in internal storage
                if (File.Exists(targetFile))
                {
                    if (prod.ImagePath != fileNameOnly)
                    {
                        prod.ImagePath = fileNameOnly;
                        anyMigrated = true;
                    }
                    continue;
                }

                // If pointing to external path (e.g. in Downloads or Desktop) that exists
                if (File.Exists(prod.ImagePath))
                {
                    try
                    {
                        var ext = Path.GetExtension(prod.ImagePath);
                        if (string.IsNullOrEmpty(ext)) ext = ".jpg";
                        var safeFileName = $"prod_{prod.Id}_{Guid.NewGuid():N[..8]}{ext}";
                        var destPath = Path.Combine(imagesDir, safeFileName);
                        File.Copy(prod.ImagePath, destPath, overwrite: true);
                        prod.ImagePath = safeFileName;
                        anyMigrated = true;
                    }
                    catch { }
                }
            }

            if (anyMigrated)
            {
                await context.SaveChangesAsync();
            }
        }
        catch { }

        await context.SaveChangesAsync();
    }
}
