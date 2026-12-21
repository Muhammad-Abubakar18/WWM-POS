using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Services;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Xunit;

namespace POSBilling.Tests;

public class SalesmanLedgerTests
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
    public async Task MonthlyStatement_ComputesBaseCommissionBonusAdvancesFinesAndExpenseSyncAccurately()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var user = new User
            {
                Id = 1,
                Username = "admin",
                FullName = "Admin",
                PasswordHash = "hash",
                Role = UserRole.Cashier,
                IsActive = true
            };
            var category = new Category { Name = "Jackets", IsActive = true };
            var salesman = new Salesman
            {
                Name = "Hamza",
                Phone = "03001112222",
                CommissionRate = 10m,
                CommissionBasis = CommissionBasis.PercentOfSale,
                MonthlySalary = 25000m,
                IsActive = true
            };
            context.Users.Add(user);
            context.Categories.Add(category);
            context.Salesmen.Add(salesman);
            await context.SaveChangesAsync();

            var prod = new Product
            {
                Name = "Jacket A",
                CategoryId = category.Id,
                PurchasePrice = 3000m,
                SellingPrice = 5000m,
                CurrentStock = 20,
                Unit = "Pcs",
                IsActive = true
            };
            context.Products.Add(prod);
            await context.SaveChangesAsync();

            var saleDate = new DateTime(2026, 12, 10, 14, 0, 0);
            var completedSale = new Sale
            {
                InvoiceNumber = "INV-1001",
                SalesmanId = salesman.Id,
                UserId = user.Id,
                SaleDate = saleDate,
                SubTotal = 10000m,
                TotalAmount = 10000m,
                PaidAmount = 10000m,
                PaymentMethod = PaymentMethod.Cash,
                OrderType = OrderType.WalkIn,
                Status = SaleStatus.Completed,
                SaleItems = new List<SaleItem>
                {
                    new() { ProductId = prod.Id, Quantity = 2, UnitPrice = 5000m, TotalPrice = 10000m, UnitCost = 3000m, TotalCost = 6000m }
                }
            };
            var cancelledSale = new Sale
            {
                InvoiceNumber = "INV-1002",
                SalesmanId = salesman.Id,
                UserId = user.Id,
                SaleDate = saleDate,
                SubTotal = 5000m,
                TotalAmount = 5000m,
                PaidAmount = 0m,
                PaymentMethod = PaymentMethod.Cash,
                OrderType = OrderType.WalkIn,
                Status = SaleStatus.Cancelled,
                SaleItems = new List<SaleItem>
                {
                    new() { ProductId = prod.Id, Quantity = 1, UnitPrice = 5000m, TotalPrice = 5000m, UnitCost = 3000m, TotalCost = 3000m }
                }
            };
            context.Sales.AddRange(completedSale, cancelledSale);
            await context.SaveChangesAsync();

            var ledgerService = new SalesmanLedgerService(context);

            var adv = await ledgerService.AddEntryAsync(new CreateSalesmanLedgerEntryDto(
                salesman.Id, new DateTime(2026, 12, 5), SalesmanLedgerType.AdvanceSalary, 5000m, "Mid-month advance", RecordAsExpense: true, CreatedByUserId: 1));
            Assert.NotNull(adv.ExpenseId);

            await ledgerService.AddEntryAsync(new CreateSalesmanLedgerEntryDto(
                salesman.Id, new DateTime(2026, 12, 8), SalesmanLedgerType.Fine, 500m, "Late arrival fine", RecordAsExpense: false, CreatedByUserId: 1));

            await ledgerService.AddEntryAsync(new CreateSalesmanLedgerEntryDto(
                salesman.Id, new DateTime(2026, 12, 12), SalesmanLedgerType.Bonus, 1500m, "Performance bonus", RecordAsExpense: false, CreatedByUserId: 1));

            await ledgerService.AddEntryAsync(new CreateSalesmanLedgerEntryDto(
                salesman.Id, new DateTime(2026, 12, 20), SalesmanLedgerType.SalaryPaid, 10000m, "Partial salary payout", RecordAsExpense: true, CreatedByUserId: 1));

            var statement = await ledgerService.GetMonthlyStatementAsync(salesman.Id, 2026, 12);

            Assert.Equal(25000m, statement.BaseSalary);
            Assert.Equal(1, statement.TotalSalesCount); // Cancelled sale excluded
            Assert.Equal(1000m, statement.CommissionEarned); // 10% of 10,000
            Assert.Equal(5000m, statement.TotalAdvances);
            Assert.Equal(500m, statement.TotalFines);
            Assert.Equal(1500m, statement.TotalBonuses);
            Assert.Equal(10000m, statement.TotalSalaryPaid);
            // Net Payable = 25000 + 1000 + 1500 - 5000 - 500 - 10000 = 12000
            Assert.Equal(12000m, statement.NetPayable);

            // Linked expenses created
            Assert.Equal(2, await context.Expenses.CountAsync());

            // PDF export succeeds
            var pdfBytes = ledgerService.GenerateMonthlyStatementPdf(statement);
            Assert.True(pdfBytes.Length > 500);
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

            // Deleting advance entry also removes its linked Expense
            await ledgerService.DeleteEntryAsync(adv.Id);
            Assert.Equal(1, await context.Expenses.CountAsync());
            var afterDelete = await ledgerService.GetMonthlyStatementAsync(salesman.Id, 2026, 12);
            Assert.Equal(17000m, afterDelete.NetPayable);
        }
    }
}
