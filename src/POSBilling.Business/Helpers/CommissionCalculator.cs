using System;
using System.Collections.Generic;
using System.Linq;
using POSBilling.Common.Enums;
using POSBilling.Data.Models;

namespace POSBilling.Business.Helpers;

public record SalesmanCommissionBreakdown(
    decimal NetSaleRevenue,
    decimal Profit,
    int UnitsSold,
    decimal CommissionAmount
);

/// <summary>
/// Single source of truth for calculating salesman commissions across UI reports and PDF exports.
/// </summary>
public static class CommissionCalculator
{
    public static SalesmanCommissionBreakdown Calculate(
        IEnumerable<Sale> sales,
        decimal commissionRate,
        CommissionBasis basis)
    {
        decimal netRevenue = 0m;
        decimal totalCost = 0m;
        int unitsSold = 0;

        foreach (var sale in sales)
        {
            if (sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.Returned)
                continue;

            netRevenue += Math.Max(0m, sale.SubTotal - sale.DiscountAmount - sale.ReturnAmount);

            if (sale.SaleItems == null) continue;

            foreach (var item in sale.SaleItems)
            {
                unitsSold += item.Quantity;

                if (item.TotalCost > 0)
                {
                    totalCost += item.TotalCost;
                }
                else if (item.UnitCost > 0)
                {
                    totalCost += item.Quantity * item.UnitCost;
                }
                else if (item.Product != null)
                {
                    totalCost += CostCalculator.CalculateHistoricalItemCost(item, item.Product);
                }
            }
        }

        decimal profit = Math.Max(0m, netRevenue - totalCost);
        decimal rate = Math.Max(0m, commissionRate);

        decimal commission = basis switch
        {
            CommissionBasis.PercentOfProfit => Math.Round(profit * rate / 100m, 2),
            CommissionBasis.PerUnit => Math.Round(unitsSold * rate, 2),
            _ => Math.Round(netRevenue * rate / 100m, 2)
        };

        return new SalesmanCommissionBreakdown(netRevenue, profit, unitsSold, commission);
    }

    public static string GetBasisLabel(CommissionBasis basis) => basis switch
    {
        CommissionBasis.PercentOfProfit => "% of Profit",
        CommissionBasis.PerUnit => "Per Product (Fixed)",
        _ => "% of Whole Sale"
    };

    public static string FormatRateDisplay(decimal rate, CommissionBasis basis, string currency = "PKR") => basis switch
    {
        CommissionBasis.PercentOfProfit => $"{rate:0.##}% (Profit)",
        CommissionBasis.PerUnit => $"{currency} {rate:N0} / unit",
        _ => $"{rate:0.##}% (Sale)"
    };
}
