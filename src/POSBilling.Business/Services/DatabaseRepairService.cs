using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.Helpers;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Serilog;

namespace POSBilling.Business.Services;

/// <summary>
/// Production-grade database self-healing service.
/// Identifies and repairs corrupted historical sale line items where costs were artificially inflated
/// by legacy measurement parsing bugs (such as double-multiplying quantity prefixes or apparel sizing numbers).
/// </summary>
public class DatabaseRepairService : IDatabaseRepairService
{
    private readonly POSBillingDbContext _context;

    public DatabaseRepairService(POSBillingDbContext context)
    {
        _context = context;
    }

    public Task<RepairCostReport> RepairHistoricalCorruptedCostsAsync(bool forceRecalculateAll = false)
    {
        return RepairHistoricalCorruptedCostsAsync(_context, forceRecalculateAll);
    }

    /// <summary>
    /// Analyzes all historical sale line items against catalog products and variants.
    /// Safely repairs corrupted UnitCost and TotalCost values to restore accurate profit margins and financial reporting.
    /// </summary>
    public static async Task<RepairCostReport> RepairHistoricalCorruptedCostsAsync(POSBillingDbContext context, bool forceRecalculateAll = false)
    {
        try
        {
            var saleItems = await context.SaleItems
                .Include(si => si.Product)
                .Include(si => si.ProductVariant)
                .Where(si => si.ProductId != null && !si.IsOutsourced)
                .ToListAsync();

            int scanned = saleItems.Count;
            int repaired = 0;
            decimal totalDifference = 0m;

            var discreteUnits = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "pcs", "pc", "piece", "pieces", "box", "boxes", "pair", "pairs", "set", "sets", "doz", "dozen"
            };

            foreach (var item in saleItems)
            {
                if (item.Product == null) continue;

                var product = item.Product;
                if (product.PurchasePrice <= 0 && item.ProductVariant?.PurchasePrice is null or <= 0)
                {
                    // If product has 0 purchase price and item already has 0 cost, nothing to repair
                    continue;
                }

                decimal expectedTotalCost = CostCalculator.CalculateHistoricalItemCost(item, product);
                decimal expectedUnitCost = item.Quantity > 0 ? Math.Round(expectedTotalCost / item.Quantity, 2) : product.PurchasePrice;

                bool isCorrupted = false;

                if (forceRecalculateAll)
                {
                    if (Math.Abs(item.TotalCost - expectedTotalCost) > 0.05m || Math.Abs(item.UnitCost - expectedUnitCost) > 0.05m)
                    {
                        isCorrupted = true;
                    }
                }
                else
                {
                    // Pattern 1: Exact {qty}x double multiplier bug
                    // UnitCost was assigned (BasePurchasePrice * Quantity) and TotalCost became (BasePurchasePrice * Quantity * Quantity)
                    if (item.Quantity > 1 && Math.Abs(item.UnitCost - (product.PurchasePrice * item.Quantity)) < 0.01m)
                    {
                        isCorrupted = true;
                    }
                    // Pattern 2: TotalCost inflated far beyond expected (e.g. > 150% of expected) and exceeding total price
                    else if (expectedTotalCost > 0 && item.TotalCost > (expectedTotalCost * 1.5m) && (item.TotalCost > item.TotalPrice * 1.1m || item.UnitCost > product.PurchasePrice * 1.5m))
                    {
                        isCorrupted = true;
                    }
                    // Pattern 3: Discrete unit items (Pcs, Box, Pair, Set) with UnitCost multiplied by size digits (e.g. 24, 36, 40)
                    else if (!string.IsNullOrEmpty(product.Unit) && discreteUnits.Contains(product.Unit) && item.ProductVariant?.PurchasePrice == null && item.UnitCost >= product.PurchasePrice * 2m && expectedUnitCost < item.UnitCost)
                    {
                        isCorrupted = true;
                    }
                    // Pattern 4: Mathematical inconsistency between UnitCost and TotalCost (accounting for 2-decimal unit rounding drift)
                    else if (item.UnitCost > 0 &&
                             Math.Abs(item.TotalCost - (item.UnitCost * item.Quantity)) > Math.Max(0.10m, 0.006m * item.Quantity))
                    {
                        isCorrupted = true;
                    }
                }

                // Guard against no-op repairs (guarantees 100% idempotency)
                if (isCorrupted &&
                    Math.Abs(item.TotalCost - expectedTotalCost) <= 0.01m &&
                    Math.Abs(item.UnitCost - expectedUnitCost) <= 0.01m)
                {
                    isCorrupted = false;
                }

                if (isCorrupted)
                {
                    decimal diff = item.TotalCost - expectedTotalCost;
                    item.UnitCost = expectedUnitCost;
                    item.TotalCost = expectedTotalCost;

                    repaired++;
                    totalDifference += diff;
                }
            }

            if (repaired > 0)
            {
                await context.SaveChangesAsync();
                Log.Information("[DatabaseRepairService] Successfully repaired {RepairedCount} of {ScannedCount} historical sale items. Restored margin accuracy by {TotalDiff:N2} PKR.",
                    repaired, scanned, totalDifference);
            }
            else
            {
                Log.Information("[DatabaseRepairService] Database integrity check complete. Scanned {ScannedCount} items; 0 corrupted costs detected.", scanned);
            }

            return new RepairCostReport(scanned, repaired, totalDifference, true, $"Successfully inspected {scanned} items. Repaired {repaired} items.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DatabaseRepairService] Error during historical cost repair.");
            return new RepairCostReport(0, 0, 0m, false, ex.Message);
        }
    }

    /// <summary>
    /// Synchronizes historical Payments rows with parent Sale.PaidAmount / TotalAmount / Status.
    /// Safely heals legacy records where receipt edits or partial settlements left orphaned,
    /// duplicate, or missing Payment entries so Cash in Drawer, Reports, and Customer Ledgers stay 100% aligned.
    /// </summary>
    public static async Task<int> RepairPaymentSynchronizationAsync(POSBillingDbContext context)
    {
        try
        {
            var salesWithPayments = await context.Sales
                .Include(s => s.Payments)
                .Where(s => s.Payments.Any())
                .ToListAsync();

            int repairedSales = 0;

            foreach (var sale in salesWithPayments)
            {
                var payments = sale.Payments.OrderBy(p => p.PaidAt).ThenBy(p => p.Id).ToList();

                // 1. Remove orphaned payment records on Cancelled or Returned sales
                if (sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.Returned)
                {
                    context.Payments.RemoveRange(payments);
                    repairedSales++;
                    continue;
                }

                decimal effectivePaid = Math.Min(Math.Max(0m, sale.PaidAmount), Math.Max(0m, sale.TotalAmount));
                decimal paymentsSum = payments.Sum(p => p.Amount);

                if (Math.Abs(effectivePaid - paymentsSum) <= 0.01m)
                    continue;

                if (effectivePaid <= 0m)
                {
                    context.Payments.RemoveRange(payments);
                    repairedSales++;
                }
                else if (paymentsSum < effectivePaid)
                {
                    // Backfill missing initial upfront payment (dated at original sale date)
                    decimal missing = Math.Round(effectivePaid - paymentsSum, 2);
                    var channel = (sale.PaymentMethod == PaymentMethod.Card) ? PaymentMethod.Card : PaymentMethod.Cash;
                    context.Payments.Add(new Payment
                    {
                        SaleId = sale.Id,
                        Method = channel,
                        Amount = missing,
                        PaidAt = sale.SaleDate,
                        Reference = $"Initial payment (auto-reconciled) for Inv #{sale.InvoiceNumber}"
                    });
                    repairedSales++;
                }
                else
                {
                    // Excess payments recorded (e.g. superseded duplicate settlements before receipt edit)
                    // Trim from oldest superseded entries first so the final settlement date/entry is preserved
                    decimal excess = Math.Round(paymentsSum - effectivePaid, 2);
                    foreach (var p in payments)
                    {
                        if (excess <= 0.01m) break;
                        if (p.Amount <= excess + 0.01m)
                        {
                            excess -= p.Amount;
                            context.Payments.Remove(p);
                        }
                        else
                        {
                            p.Amount = Math.Round(p.Amount - excess, 2);
                            excess = 0m;
                        }
                    }
                    repairedSales++;
                }
            }

            if (repairedSales > 0)
            {
                await context.SaveChangesAsync();
                Log.Information("[DatabaseRepairService] Reconciled payment synchronization for {Count} historical sales.", repairedSales);
            }

            return repairedSales;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DatabaseRepairService] Error during payment synchronization repair.");
            return 0;
        }
    }
}
