using POSBilling.Business.Interfaces;
using POSBilling.Business.Services;
using POSBilling.Data.Context;
using POSBilling.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Business;

/// <summary>
/// Extension method to register all application services with the DI container.
/// Call this from Program.cs: services.AddDrMusaServices(connectionString);
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddDrMusaServices(
        this IServiceCollection services, string connectionString)
    {
        // Database
        services.AddDbContext<POSBillingDbContext>(options =>
            options.UseSqlite(connectionString));

        // Repositories
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ISaleRepository, SaleRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ISupplierRepository, SupplierRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<IExchangeRepository, ExchangeRepository>();
        services.AddScoped<ISalesmanRepository, SalesmanRepository>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<IUnitOfMeasureRepository, UnitOfMeasureRepository>();
        // Business Services
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ISaleService, SaleService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<ISettingService, SettingService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IReportPdfService, ReportPdfService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<IExchangeService, ExchangeService>();
        services.AddScoped<ISalesmanService, SalesmanService>();
        services.AddScoped<ISalesmanLedgerService, SalesmanLedgerService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<IUnitOfMeasureService, UnitOfMeasureService>();
        services.AddScoped<ISupplyService, SupplyService>();
        services.AddScoped<IBillOcrEngine, LocalBillOcrEngine>();
        services.AddScoped<IBillMatchingService, BillMatchingService>();
        services.AddScoped<IDatabaseRepairService, DatabaseRepairService>();
        services.AddScoped<IBarcodeGeneratorService, BarcodeGeneratorService>();
        return services;
    }
}
