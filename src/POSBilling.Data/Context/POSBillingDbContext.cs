using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Context;

public class POSBillingDbContext : DbContext
{
    public POSBillingDbContext(DbContextOptions<POSBillingDbContext> options) : base(options) { }

    // DbSets — one per database table
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<Salesman> Salesmen => Set<Salesman>();
    public DbSet<SalesmanLedgerEntry> SalesmanLedgerEntries => Set<SalesmanLedgerEntry>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<Exchange> Exchanges => Set<Exchange>();
    public DbSet<Inventory> Inventories => Set<Inventory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<UserLog> UserLogs => Set<UserLog>();
    public DbSet<SupplierHistory> SupplierHistories => Set<SupplierHistory>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<SupplyShipment> SupplyShipments => Set<SupplyShipment>();
    public DbSet<SupplyShipmentItem> SupplyShipmentItems => Set<SupplyShipmentItem>();
    public DbSet<SupplyHistoryLog> SupplyHistoryLogs => Set<SupplyHistoryLog>();
    public DbSet<ProductAlias> ProductAliases => Set<ProductAlias>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply all entity configurations from the Configurations folder
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(POSBillingDbContext).Assembly);
    }
}
