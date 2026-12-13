using POSBilling.Data.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace POSBilling.Data;

/// <summary>
/// Design-time factory used exclusively by EF Core CLI tools (dotnet ef migrations).
/// Not used at runtime — the DI container handles the real DbContext.
/// </summary>
public class POSBillingDbContextFactory : IDesignTimeDbContextFactory<POSBillingDbContext>
{
    public POSBillingDbContext CreateDbContext(string[] args)
    {
        var dbPath = Path.GetFullPath(Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "..", "..", "..", "..", "..", "database", "POSBilling.db"));

        var optionsBuilder = new DbContextOptionsBuilder<POSBillingDbContext>();
        optionsBuilder.UseSqlite($"Data Source={dbPath}");

        return new POSBillingDbContext(optionsBuilder.Options);
    }
}
