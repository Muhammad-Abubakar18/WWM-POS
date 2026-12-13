using POSBilling.Business.Helpers;
using POSBilling.Data.Models;
using Xunit;

namespace POSBilling.Tests;

public class CostCalculatorTests
{
    [Fact]
    public void CalculateCostFromSizeAndUnit_FootMeasurement_CalculatesExactMultiplierCost()
    {
        // 4ft Carrom board at base cost 70 PKR/ft -> 280 PKR cost
        decimal baseCost = 70m;
        string unit = "Ft";
        string size = "4ft";

        decimal totalCost = CostCalculator.CalculateCostFromSizeAndUnit(baseCost, unit, size);

        Assert.Equal(280m, totalCost);
    }

    [Fact]
    public void CalculateHistoricalItemCost_CompositeVariantDumbbells_CalculatesExactCost()
    {
        // Dumbles base cost: 100 PKR/kg
        // Sale: 2x 1kg + 1x 2kg = 4kg total -> 400 PKR cost
        var product = new Product
        {
            Name = "Dumbbells",
            Unit = "Kg",
            PurchasePrice = 100m,
            SellingPrice = 150m
        };

        var saleItem = new SaleItem
        {
            Quantity = 3,
            SelectedSize = "2x 1kg, 1x 2kg",
            UnitPrice = 150m,
            TotalPrice = 600m
        };

        decimal itemCost = CostCalculator.CalculateHistoricalItemCost(saleItem, product);

        Assert.Equal(400m, itemCost);
    }

    [Fact]
    public void CalculateHistoricalItemCost_UserCarromBoardSale_YieldsExact120Profit()
    {
        // User's exact scenario: Base cost 70/ft, sold 4ft carrom board for 400 PKR
        var product = new Product
        {
            Name = "Carrom Board",
            Unit = "Ft",
            PurchasePrice = 70m,
            SellingPrice = 100m
        };

        var saleItem = new SaleItem
        {
            Quantity = 1,
            SelectedSize = "1x 4ft",
            UnitPrice = 400m,
            TotalPrice = 400m
        };

        decimal calculatedCost = CostCalculator.CalculateHistoricalItemCost(saleItem, product);
        decimal profit = saleItem.TotalPrice - calculatedCost;

        Assert.Equal(280m, calculatedCost);
        Assert.Equal(120m, profit);
    }

    [Fact]
    public void CalculateCostFromSizeAndUnit_CartPrefix_DoesNotMultiplyBasePurchasePriceForDiscreteUnits()
    {
        // Client issue: "30x blue black green 24\36box", base purchase price 950 PKR, unit Box
        // Must NOT multiply 950 * 30!
        decimal baseCost = 950m;
        string unit = "Box";
        string sizeText = "30x blue black green 24\\36box";

        decimal unitCost = CostCalculator.CalculateCostFromSizeAndUnit(baseCost, unit, sizeText);

        Assert.Equal(950m, unitCost);
    }

    [Fact]
    public void CalculateHistoricalItemCost_CartPrefix30x_CalculatesAccurateTotalCost()
    {
        var product = new Product
        {
            Name = "KIDS TRINDA TRACK SUIT",
            Unit = "Box",
            PurchasePrice = 950m,
            SellingPrice = 1100m
        };

        var saleItem = new SaleItem
        {
            Quantity = 30,
            SelectedSize = "30x blue black green 24\\36box",
            UnitPrice = 1100m,
            TotalPrice = 33000m
        };

        decimal totalCost = CostCalculator.CalculateHistoricalItemCost(saleItem, product);

        // 30 items * 950 = 28,500 total cost (NOT 855,000!)
        Assert.Equal(28500m, totalCost);
        decimal profit = saleItem.TotalPrice - totalCost;
        Assert.Equal(4500m, profit); // Positive margin of PKR 4,500
    }

    [Fact]
    public void CalculateCostFromSizeAndUnit_DiscreteUnits_ApparelSizesAndColors_DoNotTriggerMultipliers()
    {
        decimal baseCost = 1500m;

        // Size with numbers like 24\36, 40, 42, M, XL on discrete units like Pcs or Box
        Assert.Equal(1500m, CostCalculator.CalculateCostFromSizeAndUnit(baseCost, "Pcs", "24\\36"));
        Assert.Equal(1500m, CostCalculator.CalculateCostFromSizeAndUnit(baseCost, "Pcs", "Size 42"));
        Assert.Equal(1500m, CostCalculator.CalculateCostFromSizeAndUnit(baseCost, "Pcs", "Medium (M)"));
        Assert.Equal(1500m, CostCalculator.CalculateCostFromSizeAndUnit(baseCost, "Pcs", "24x MIX"));
        Assert.Equal(1500m, CostCalculator.CalculateCostFromSizeAndUnit(baseCost, "Box", "10x Blue 40"));
    }

    [Fact]
    public void CalculateCostFromSizeAndUnit_ContinuousUnits_ContinuousMultiplierStillWorks()
    {
        // Continuous length/weight units
        Assert.Equal(280m, CostCalculator.CalculateCostFromSizeAndUnit(70m, "Ft", "4ft"));
        Assert.Equal(500m, CostCalculator.CalculateCostFromSizeAndUnit(100m, "Kg", "5kg"));
        Assert.Equal(50m, CostCalculator.CalculateCostFromSizeAndUnit(100m, "Kg", "500g"));
        Assert.Equal(300m, CostCalculator.CalculateCostFromSizeAndUnit(100m, "m", "3m"));
    }
}
