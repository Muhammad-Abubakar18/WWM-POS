using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Exceptions;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Business.Services;

public class SupplierService : ISupplierService
{
    private readonly ISupplierRepository _supplierRepository;
    private readonly POSBillingDbContext _context;

    public SupplierService(ISupplierRepository supplierRepository, POSBillingDbContext context)
    {
        _supplierRepository = supplierRepository;
        _context = context;
    }

    public async Task<IEnumerable<SupplierDto>> GetAllAsync()
    {
        var suppliers = await _supplierRepository.GetAllAsync();
        return suppliers.Select(SupplierDto.FromEntity).ToList();
    }

    public async Task<IEnumerable<SupplierDto>> GetActiveSuppliersAsync()
    {
        var suppliers = await _supplierRepository.GetAllAsync();
        return suppliers.Where(s => s.IsActive).Select(SupplierDto.FromEntity).ToList();
    }

    public async Task<SupplierDto?> GetByIdAsync(int id)
    {
        var supplier = await _supplierRepository.GetByIdAsync(id);
        return supplier != null ? SupplierDto.FromEntity(supplier) : null;
    }

    public async Task<SupplierDto> CreateAsync(SupplierDto supplierDto)
    {
        if (string.IsNullOrWhiteSpace(supplierDto.Name))
            throw new ValidationException("Supplier Name is required.");

        var allSuppliers = await _supplierRepository.GetAllAsync();
        var existing = allSuppliers.Where(s => s.Name.ToLower() == supplierDto.Name.ToLower());
        if (existing.Any())
            throw new ValidationException("A supplier with this name already exists.");

        var entity = supplierDto.ToEntity();
        entity.CreatedAt = DateTime.Now;
        entity.IsActive = true;

        await _supplierRepository.AddAsync(entity);
        return SupplierDto.FromEntity(entity);
    }

    public async Task UpdateAsync(SupplierDto supplierDto)
    {
        if (string.IsNullOrWhiteSpace(supplierDto.Name))
            throw new ValidationException("Supplier Name is required.");

        var existing = await _supplierRepository.GetByIdAsync(supplierDto.Id);
        if (existing == null)
            throw new NotFoundException("Supplier", supplierDto.Id);

        // Check for duplicate name
        var allSuppliers = await _supplierRepository.GetAllAsync();
        var duplicateCheck = allSuppliers.Where(s => s.Name.ToLower() == supplierDto.Name.ToLower() && s.Id != supplierDto.Id);
        if (duplicateCheck.Any())
            throw new ValidationException("Another supplier with this name already exists.");

        existing.Name = supplierDto.Name;
        existing.SupplierOf = supplierDto.SupplierOf;
        existing.Phone = supplierDto.Phone;
        existing.Address = supplierDto.Address;
        existing.TotalAmount = supplierDto.TotalAmount;
        existing.TotalPaidAmount = supplierDto.TotalPaidAmount;
        existing.TotalPendingAmount = supplierDto.TotalPendingAmount;
        existing.DueDate = supplierDto.DueDate;
        existing.DueDateAlertDays = supplierDto.DueDateAlertDays;
        
        await _supplierRepository.UpdateAsync(existing);
    }

    public async Task DeleteAsync(int id)
    {
        var supplier = await _supplierRepository.GetSupplierWithPurchasesByIdAsync(id);
        if (supplier == null)
            throw new NotFoundException("Supplier", id);

        if (supplier.Purchases != null && supplier.Purchases.Any())
        {
            throw new ValidationException("Cannot delete supplier as they have associated purchases. Consider deactivating instead.");
        }

        await _supplierRepository.DeleteAsync(id);
    }

    public async Task ToggleStatusAsync(int id)
    {
        var supplier = await _supplierRepository.GetByIdAsync(id);
        if (supplier == null)
            throw new NotFoundException("Supplier", id);

        supplier.IsActive = !supplier.IsActive;
        await _supplierRepository.UpdateAsync(supplier);
    }

    public async Task<IEnumerable<SupplierDto>> GetPendingPaymentAlertsAsync()
    {
        var suppliers = await _supplierRepository.GetAllAsync();
        var dtos = suppliers.Select(SupplierDto.FromEntity).ToList();
        return dtos.Where(s => s.IsPaymentAlertTriggered).OrderBy(s => s.DueDate);
    }

    public async Task RecordClearHistoryAsync(SupplierHistoryDto historyDto)
    {
        var entity = historyDto.ToEntity();
        entity.ClearedAt = DateTime.Now;
        await _context.SupplierHistories.AddAsync(entity);
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<SupplierHistoryDto>> GetSupplierHistoryAsync()
    {
        return await _context.SupplierHistories
            .AsNoTracking()
            .OrderByDescending(h => h.ClearedAt)
            .Select(h => SupplierHistoryDto.FromEntity(h))
            .ToListAsync();
    }

    public async Task DeleteSupplierHistoryAsync(int historyId)
    {
        var history = await _context.SupplierHistories.FindAsync(historyId);
        if (history == null)
            throw new NotFoundException("Supplier History Record", historyId);

        if (history.RemainingAmount > 0 || (!string.IsNullOrWhiteSpace(history.Status) && !history.Status.StartsWith("Fully")))
        {
            throw new ValidationException("Cannot delete history record for partially cleared supplier payment. Only fully cleared records can be deleted.");
        }

        _context.SupplierHistories.Remove(history);
        await _context.SaveChangesAsync();
    }

    public async Task<VendorLedgerDto?> GetVendorLedgerAsync(int supplierId, DateTime? fromDate = null, DateTime? toDate = null)
    {
        var supplier = await _context.Suppliers
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == supplierId);

        if (supplier == null) return null;

        var rawEvents = new List<VendorLedgerEntryDto>();
        string supplierNameNorm = supplier.Name.Trim().ToLowerInvariant();

        // 1. Purchase Invoices linked to SupplierId
        var purchases = await _context.Purchases
            .AsNoTracking()
            .Include(p => p.PurchaseItems).ThenInclude(pi => pi.Product)
            .Where(p => p.SupplierId == supplierId && !p.IsReturned)
            .OrderBy(p => p.PurchaseDate)
            .ToListAsync();

        decimal recordedPurchaseDebits = 0m;
        decimal recordedPurchasePayments = 0m;

        foreach (var purchase in purchases)
        {
            var items = (purchase.PurchaseItems ?? new List<PurchaseItem>())
                .Select(pi => new VendorLedgerItemDetailDto(
                    ProductName: string.IsNullOrWhiteSpace(pi.Product?.Name) ? $"Product #{pi.ProductId}" : pi.Product.Name,
                    Quantity: pi.Quantity,
                    UnitPrice: pi.UnitPrice,
                    TotalPrice: pi.TotalPrice
                ))
                .ToList();

            rawEvents.Add(new VendorLedgerEntryDto(
                Date: purchase.PurchaseDate,
                EntryType: VendorLedgerEntryType.Bill,
                Reference: string.IsNullOrWhiteSpace(purchase.InvoiceNumber) ? $"PUR-{purchase.Id}" : purchase.InvoiceNumber,
                Description: string.IsNullOrWhiteSpace(purchase.Notes) ? "Purchase Bill" : $"Purchase Bill — {purchase.Notes}",
                Debit: purchase.TotalAmount,
                Credit: 0m,
                RunningBalance: 0m,
                Items: items
            ));
            recordedPurchaseDebits += purchase.TotalAmount;
        }

        // 2. Import Supply Shipments matched by PartyName
        var importShipments = await _context.SupplyShipments
            .AsNoTracking()
            .Include(s => s.Items)
            .Include(s => s.HistoryLogs)
            .Where(s => s.Type == Common.Enums.SupplyType.Import &&
                        s.PartyName.Trim().ToLower() == supplierNameNorm)
            .OrderBy(s => s.OrderDate)
            .ToListAsync();

        decimal recordedShipmentDebits = 0m;
        decimal recordedShipmentPayments = 0m;

        foreach (var shipment in importShipments)
        {
            var items = (shipment.Items ?? new List<SupplyShipmentItem>())
                .Select(si =>
                {
                    var variant = string.Join(", ", new[] { si.SelectedColor, si.SelectedSize }.Where(v => !string.IsNullOrWhiteSpace(v)));
                    return new VendorLedgerItemDetailDto(
                        ProductName: si.ProductName,
                        Quantity: si.Quantity,
                        UnitPrice: si.UnitPrice,
                        TotalPrice: si.TotalPrice,
                        VariantDetails: string.IsNullOrWhiteSpace(variant) ? null : variant
                    );
                })
                .ToList();

            rawEvents.Add(new VendorLedgerEntryDto(
                Date: shipment.OrderDate,
                EntryType: VendorLedgerEntryType.Bill,
                Reference: shipment.InvoiceNumber,
                Description: string.IsNullOrWhiteSpace(shipment.Notes) ? "Import Consignment Bill" : $"Import Consignment — {shipment.Notes}",
                Debit: shipment.TotalAmount,
                Credit: 0m,
                RunningBalance: 0m,
                HandledBy: shipment.CreatedBy,
                Items: items
            ));
            recordedShipmentDebits += shipment.TotalAmount;

            var payLogs = (shipment.HistoryLogs ?? new List<SupplyHistoryLog>())
                .Where(l => l.PaidAmount > 0)
                .OrderBy(l => l.LoggedAt)
                .ToList();

            if (payLogs.Count > 0)
            {
                foreach (var log in payLogs)
                {
                    rawEvents.Add(new VendorLedgerEntryDto(
                        Date: log.LoggedAt,
                        EntryType: VendorLedgerEntryType.Payment,
                        Reference: $"PAY-{shipment.InvoiceNumber}",
                        Description: string.IsNullOrWhiteSpace(log.Notes) ? $"Consignment Payment ({log.Status})" : $"{log.Status} — {log.Notes}",
                        Debit: 0m,
                        Credit: log.PaidAmount,
                        RunningBalance: 0m,
                        HandledBy: log.HandledBy
                    ));
                    recordedShipmentPayments += log.PaidAmount;
                }
            }
            else if (shipment.PaidAmount > 0)
            {
                rawEvents.Add(new VendorLedgerEntryDto(
                    Date: shipment.OrderDate,
                    EntryType: VendorLedgerEntryType.Payment,
                    Reference: $"PAY-{shipment.InvoiceNumber}",
                    Description: "Consignment Payment",
                    Debit: 0m,
                    Credit: shipment.PaidAmount,
                    RunningBalance: 0m,
                    HandledBy: shipment.CreatedBy
                ));
                recordedShipmentPayments += shipment.PaidAmount;
            }
        }

        // 3. Outsourced / Arranged Items matched by OutsourceSupplier
        var outsourceItems = await _context.SaleItems
            .AsNoTracking()
            .Include(si => si.Sale)
            .Where(si => si.IsOutsourced &&
                         si.OutsourceSupplier != null &&
                         si.OutsourceSupplier.Trim().ToLower() == supplierNameNorm &&
                         si.Sale != null &&
                         si.Sale.Status != Common.Enums.SaleStatus.Cancelled &&
                         si.Sale.Status != Common.Enums.SaleStatus.Returned)
            .ToListAsync();

        foreach (var oi in outsourceItems)
        {
            decimal cost = oi.TotalCost > 0 ? oi.TotalCost : oi.UnitCost * oi.Quantity;
            string itemName = string.IsNullOrWhiteSpace(oi.OutsourceItemName) ? "Arranged Item" : oi.OutsourceItemName;
            string settleTag = oi.IsCostSettled ? "Settled" : "Pending Cost";

            rawEvents.Add(new VendorLedgerEntryDto(
                Date: oi.Sale!.SaleDate,
                EntryType: VendorLedgerEntryType.OutsourceBill,
                Reference: oi.Sale.InvoiceNumber,
                Description: $"Outsource Item: {itemName} [{settleTag}]",
                Debit: cost,
                Credit: 0m,
                RunningBalance: 0m,
                Items: new List<VendorLedgerItemDetailDto>
                {
                    new(itemName, oi.Quantity, oi.UnitCost, cost)
                }
            ));
        }

        // 4. Direct Supplier Payment Clearances (SupplierHistories)
        var histories = await _context.SupplierHistories
            .AsNoTracking()
            .Where(h => h.SupplierId == supplierId)
            .OrderBy(h => h.ClearedAt)
            .ToListAsync();

        decimal recordedClearances = 0m;
        foreach (var h in histories)
        {
            if (h.ClearedAmount <= 0) continue;

            rawEvents.Add(new VendorLedgerEntryDto(
                Date: h.ClearedAt,
                EntryType: VendorLedgerEntryType.Payment,
                Reference: $"CLR-{h.Id:D4}",
                Description: $"Vendor Payment ({h.Status})" + (string.IsNullOrWhiteSpace(h.ReceivedBy) ? "" : $" • Recv: {h.ReceivedBy}"),
                Debit: 0m,
                Credit: h.ClearedAmount,
                RunningBalance: 0m,
                HandledBy: h.ReceivedBy
            ));
            recordedClearances += h.ClearedAmount;
        }

        // 5. Reconcile legacy manual Supplier balance if Supplier.TotalAmount / TotalPaidAmount exceed itemized records
        decimal totalItemizedDebits = recordedPurchaseDebits + recordedShipmentDebits;
        decimal totalItemizedCredits = recordedPurchasePayments + recordedShipmentPayments + recordedClearances;

        if (supplier.TotalAmount > totalItemizedDebits + 0.01m)
        {
            decimal manualDebit = supplier.TotalAmount - totalItemizedDebits;
            rawEvents.Add(new VendorLedgerEntryDto(
                Date: supplier.CreatedAt,
                EntryType: VendorLedgerEntryType.Adjustment,
                Reference: $"OPEN-V{supplier.Id:D3}",
                Description: "Opening / Manual Vendor Balance",
                Debit: manualDebit,
                Credit: 0m,
                RunningBalance: 0m
            ));
        }

        if (supplier.TotalPaidAmount > totalItemizedCredits + 0.01m)
        {
            decimal manualCredit = supplier.TotalPaidAmount - totalItemizedCredits;
            rawEvents.Add(new VendorLedgerEntryDto(
                Date: supplier.CreatedAt,
                EntryType: VendorLedgerEntryType.Payment,
                Reference: $"PAID-V{supplier.Id:D3}",
                Description: "Opening / Manual Payment Recorded",
                Debit: 0m,
                Credit: manualCredit,
                RunningBalance: 0m
            ));
        }

        // Sort chronologically
        var sortedEvents = rawEvents
            .OrderBy(e => e.Date)
            .ThenBy(e => e.EntryType == VendorLedgerEntryType.Payment ? 1 : 0)
            .ToList();

        DateTime? start = fromDate?.Date;
        DateTime? end = toDate?.Date.AddDays(1).AddTicks(-1);

        decimal openingBalance = 0m;
        var filteredEntries = new List<VendorLedgerEntryDto>();

        foreach (var ev in sortedEvents)
        {
            if (start.HasValue && ev.Date < start.Value)
            {
                openingBalance += ev.Debit - ev.Credit;
                continue;
            }
            if (end.HasValue && ev.Date > end.Value)
            {
                continue;
            }
            filteredEntries.Add(ev);
        }

        decimal running = openingBalance;
        var finalEntries = new List<VendorLedgerEntryDto>(filteredEntries.Count);
        foreach (var ev in filteredEntries)
        {
            running += ev.Debit - ev.Credit;
            finalEntries.Add(ev with { RunningBalance = running });
        }

        decimal totalBills = finalEntries.Sum(e => e.Debit);
        decimal totalPaid = finalEntries.Sum(e => e.Credit);
        int billsCount = finalEntries.Count(e => e.Debit > 0);
        int paymentsCount = finalEntries.Count(e => e.Credit > 0);

        var summary = new VendorLedgerSummaryDto(
            TotalBills: totalBills,
            TotalPaid: totalPaid,
            CurrentPayable: running,
            TotalBillsCount: billsCount,
            TotalPaymentsCount: paymentsCount,
            FirstTransactionDate: finalEntries.FirstOrDefault()?.Date,
            LastTransactionDate: finalEntries.LastOrDefault()?.Date
        );

        return new VendorLedgerDto(
            SupplierId: supplier.Id,
            SupplierName: supplier.Name,
            SupplierOf: supplier.SupplierOf,
            Phone: supplier.Phone,
            Address: supplier.Address,
            DueDate: supplier.DueDate,
            DateFrom: fromDate,
            DateTo: toDate,
            OpeningBalance: openingBalance,
            Summary: summary,
            Entries: finalEntries
        );
    }
}
