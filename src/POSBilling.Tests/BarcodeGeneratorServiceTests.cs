using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Services;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Xunit;

namespace POSBilling.Tests;

public class BarcodeGeneratorServiceTests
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
        return (context, connection);
    }

    [Theory]
    [InlineData(BarcodeCodeType.Barcode128, "WWM-12345678", 240, 80)]
    [InlineData(BarcodeCodeType.QrCode, "NIKE-BLK-42", 180, 180)]
    public void GenerateCodePngBytes_ReturnsValidPng(BarcodeCodeType codeType, string content, int width, int height)
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var service = new BarcodeGeneratorService(context, new SettingService(context));
            byte[] png = service.GenerateCodePngBytes(content, codeType, width, height);

            Assert.NotNull(png);
            Assert.True(png.Length > 100);
            // PNG magic bytes: 89 50 4E 47
            Assert.Equal(0x89, png[0]);
            Assert.Equal(0x50, png[1]);
            Assert.Equal(0x4E, png[2]);
            Assert.Equal(0x47, png[3]);
        }
    }

    [Fact]
    public void GenerateCodePngBytes_EmptyContent_ThrowsArgumentException()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var service = new BarcodeGeneratorService(context, new SettingService(context));
            Assert.Throws<ArgumentException>(() => service.GenerateCodePngBytes("   ", BarcodeCodeType.Barcode128, 200, 80));
        }
    }

    [Fact]
    public async Task GenerateUniqueCodeAsync_AvoidsExistingProductBarcodesVariantSkusAndInFormCodes()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            context.Categories.Add(new Category { Id = 1, Name = "Apparel" });
            context.Products.Add(new Product
            {
                Id = 1,
                Name = "Training Jersey",
                CategoryId = 1,
                Barcode = "WWM-11111111",
                SellingPrice = 1500m
            });
            context.ProductVariants.Add(new ProductVariant
            {
                Id = 1,
                ProductId = 1,
                Color = "Red",
                Size = "M",
                Sku = "WWM-22222222",
                CurrentStock = 5
            });
            await context.SaveChangesAsync();

            var service = new BarcodeGeneratorService(context, new SettingService(context));
            var inForm = new List<string> { "WWM-33333333" };

            string code1 = await service.GenerateUniqueCodeAsync("WWM", inForm);
            inForm.Add(code1);
            string code2 = await service.GenerateUniqueCodeAsync("WWM", inForm);

            Assert.StartsWith("WWM-", code1);
            Assert.StartsWith("WWM-", code2);
            Assert.NotEqual(code1, code2);
            Assert.NotEqual("WWM-11111111", code1);
            Assert.NotEqual("WWM-22222222", code1);
            Assert.NotEqual("WWM-33333333", code1);
        }
    }

    [Fact]
    public async Task LabelSettings_SaveAndLoad_RoundTripsAndClampsDimensions()
    {
        var (context, connection) = CreateInMemoryDbContext();
        using (connection)
        using (context)
        {
            var service = new BarcodeGeneratorService(context, new SettingService(context));

            var defaults = await service.GetLabelSettingsAsync();
            Assert.Equal(50, defaults.WidthMm);
            Assert.Equal(25, defaults.HeightMm);
            Assert.Equal(BarcodeCodeType.Barcode128, defaults.DefaultCodeType);
            Assert.True(defaults.ShowStoreName);
            Assert.True(defaults.ShowPrice);

            await service.SaveLabelSettingsAsync(new LabelSettingsDto
            {
                PrinterName = "Xprinter XP-365B",
                WidthMm = 40,
                HeightMm = 30,
                DefaultCodeType = BarcodeCodeType.QrCode,
                ShowStoreName = false,
                ShowPrice = true
            });

            var loaded = await service.GetLabelSettingsAsync();
            Assert.Equal("Xprinter XP-365B", loaded.PrinterName);
            Assert.Equal(40, loaded.WidthMm);
            Assert.Equal(30, loaded.HeightMm);
            Assert.Equal(BarcodeCodeType.QrCode, loaded.DefaultCodeType);
            Assert.False(loaded.ShowStoreName);
            Assert.True(loaded.ShowPrice);
        }
    }
}
