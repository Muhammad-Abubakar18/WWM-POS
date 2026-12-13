using System.Threading.Tasks;

namespace POSBilling.Business.Interfaces;

public record RepairCostReport(
    int TotalItemsScanned,
    int RepairedCount,
    decimal TotalCostDifferenceRepaired,
    bool Success,
    string? Message = null
);

public interface IDatabaseRepairService
{
    /// <summary>
    /// Scans historical sale line items for corrupted UnitCost and TotalCost values caused by legacy multiplier bugs,
    /// and safely recalculates them to restore exact profit margins and financial reporting accuracy.
    /// </summary>
    Task<RepairCostReport> RepairHistoricalCorruptedCostsAsync(bool forceRecalculateAll = false);
}
