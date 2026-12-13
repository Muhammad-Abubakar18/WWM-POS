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
using QuestPDF.Infrastructure;
using Xunit;

namespace POSBilling.Tests;

public class VendorLedgerAndCreditTests
{
    private (POSBillingDbContext Context, SqliteConnection Connection) CreateInMemoryDbContext()
    {
        QuestPDF.Settings.License = LicenseType.Community;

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
    public async Task GetVendorLedgerAsync_UnifiesBillsPaymentsOutsource_AndGeneratesPdf()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var cat = new Category { Id = 1, Name = "Apparel" };
            var product = new Product { Id = 1, Name = "Tracksuit", CategoryId = 1, SellingPrice = 3000m, PurchasePrice = 2000m, CurrentStock = 10 };
            var supplier = new Supplier
            {
                Id = 1,
                Name = "Al-Noor Sports",
                SupplierOf = "Tracksuits & Kits",
                Phone = "0300-1234567",
                TotalAmount = 10000m,
                TotalPaidAmount = 4000m,
                TotalPendingAmount = 6000m,
                CreatedAt = new DateTime(2026, 12, 1)
            };

            context.Categories.Add(cat);
            context.Products.Add(product);
            context.Suppliers.Add(supplier);

            var shipment = new SupplyShipment
            {
                Id = 1,
                Type = SupplyType.Import,
                InvoiceNumber = "IMP-2026-001",
                PartyName = "Al-Noor Sports",
                OrderDate = new DateTime(2026, 12, 2),
                TotalAmount = 10000m,
                PaidAmount = 4000m,
                RemainingAmount = 6000m,
                PaymentStatus = PaymentStatus.Partial,
                Items = new List<SupplyShipmentItem>
                {
                    new() { ProductId = 1, ProductName = "Tracksuit", Quantity = 5, UnitPrice = 2000m, TotalPrice = 10000m }
                },
                HistoryLogs = new List<SupplyHistoryLog>
                {
                    new()
                    {
                        Type = SupplyType.Import,
                        InvoiceNumber = "IMP-2026-001",
                        PartyName = "Al-Noor Sports",
                        TotalAmount = 10000m,
                        PaidAmount = 4000m,
                        RemainingAmount = 6000m,
                        Status = "Initial Payment",
                        LoggedAt = new DateTime(2026, 12, 2, 11, 0, 0)
                    }
                }
            };
            context.SupplyShipments.Add(shipment);

            var clearance = new SupplierHistory
            {
                Id = 1,
                SupplierId = 1,
                SupplierName = "Al-Noor Sports",
                TotalAmount = 10000m,
                ClearedAmount = 2500m,
                RemainingAmount = 3500m,
                TotalPaidAmount = 6500m,
                ReceivedBy = "Usman",
                ClearedAt = new DateTime(2026, 12, 4),
                Status = "Partial"
            };
            context.SupplierHistories.Add(clearance);

            var sale = new Sale
            {
                Id = 1,
                InvoiceNumber = "INV-100",
                SaleDate = new DateTime(2026, 12, 3),
                SubTotal = 2500m,
                TotalAmount = 2500m,
                PaidAmount = 2500m,
                Status = SaleStatus.Completed,
                PaymentMethod = PaymentMethod.Cash,
                IsOutsourced = true,
                SaleItems = new List<SaleItem>
                {
                    new()
                    {
                        IsOutsourced = true,
                        OutsourceItemName = "Custom Boxing Gloves",
                        OutsourceSupplier = "Al-Noor Sports",
                        Quantity = 1,
                        UnitPrice = 2500m,
                        TotalPrice = 2500m,
                        UnitCost = 1800m,
                        TotalCost = 1800m,
                        IsCostSettled = true
                    }
                }
            };
            context.Sales.Add(sale);
            await context.SaveChangesAsync();

            var repo = new SupplierRepository(context);
            var service = new SupplierService(repo, context);

            var ledger = await service.GetVendorLedgerAsync(1);
            Assert.NotNull(ledger);
            Assert.Equal("Al-Noor Sports", ledger!.SupplierName);
            Assert.Equal(11800m, ledger.Summary.TotalBills);
            Assert.Equal(6500m, ledger.Summary.TotalPaid);
            Assert.Equal(5300m, ledger.Summary.CurrentPayable);
            Assert.Equal(4, ledger.Entries.Count);

            var pdfService = new ReportPdfService(context);
            byte[] detailedPdf = await pdfService.GenerateVendorDetailedLedgerPdfBytesAsync(
                ledger, "HS Sport & Fitness", "0300-0000000", "Rawalpindi", "Admin");
            byte[] summaryPdf = await pdfService.GenerateVendorSummaryLedgerPdfBytesAsync(
                ledger, "HS Sport & Fitness", "0300-0000000", "Rawalpindi", "Admin");

            Assert.NotEmpty(detailedPdf);
            Assert.NotEmpty(summaryPdf);
        }
    }

    [Fact]
    public async Task GetCreditReceivablesSummaryAsync_ReturnsOnlyCustomersWithOutstandingCredit()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var cust1 = new Customer { Id = 1, Name = "Ali Khan", Phone = "0301-1111111" };
            var cust2 = new Customer { Id = 2, Name = "Bilal Ahmed", Phone = "0302-2222222" };
            context.Customers.AddRange(cust1, cust2);

            context.Sales.AddRange(
                new Sale
                {
                    Id = 1,
                    InvoiceNumber = "INV-C1",
                    CustomerId = 1,
                    SaleDate = new DateTime(2026, 12, 1),
                    SubTotal = 5000m,
                    TotalAmount = 5000m,
                    PaidAmount = 2000m,
                    PaymentMethod = PaymentMethod.PayLater,
                    Status = SaleStatus.Pending
                },
                new Sale
                {
                    Id = 2,
                    InvoiceNumber = "INV-C2",
                    CustomerId = 2,
                    SaleDate = new DateTime(2026, 12, 2),
                    SubTotal = 3000m,
                    TotalAmount = 3000m,
                    PaidAmount = 3000m,
                    PaymentMethod = PaymentMethod.Cash,
                    Status = SaleStatus.Completed
                }
            );
            await context.SaveChangesAsync();

            var customerService = new CustomerService(context);
            var summary = await customerService.GetCreditReceivablesSummaryAsync();

            Assert.Single(summary);
            Assert.Equal("Ali Khan", summary[0].CustomerName);
            Assert.Equal(5000m, summary[0].TotalCreditGiven);
            Assert.Equal(2000m, summary[0].TotalPaid);
            Assert.Equal(3000m, summary[0].OutstandingDue);
        }
    }
}
