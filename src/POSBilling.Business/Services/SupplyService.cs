using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Models;

namespace POSBilling.Business.Services;

public class SupplyService : ISupplyService
{
    private readonly POSBillingDbContext _context;

    public SupplyService(POSBillingDbContext context)
    {
        _context = context;
    }

    public async Task<List<SupplyShipmentDto>> GetAllShipmentsAsync(SupplyType? type = null)
    {
        var query = _context.SupplyShipments
            .Include(s => s.Items)
                .ThenInclude(i => i.Product)
            .Include(s => s.Items)
                .ThenInclude(i => i.ProductVariant)
            .AsNoTracking();

        if (type.HasValue)
        {
            query = query.Where(s => s.Type == type.Value);
        }

        var list = await query.OrderByDescending(s => s.OrderDate).ThenByDescending(s => s.Id).ToListAsync();
        return list.Select(ToDto).ToList();
    }

    public async Task<SupplyShipmentDto?> GetShipmentByIdAsync(int id)
    {
        var s = await _context.SupplyShipments
            .Include(s => s.Items)
                .ThenInclude(i => i.Product)
            .Include(s => s.Items)
                .ThenInclude(i => i.ProductVariant)
            .FirstOrDefaultAsync(x => x.Id == id);

        return s == null ? null : ToDto(s);
    }

    public async Task<SupplyShipmentDto?> GetShipmentByInvoiceAsync(string invoiceNumber)
    {
        var s = await _context.SupplyShipments
            .Include(s => s.Items)
                .ThenInclude(i => i.Product)
            .Include(s => s.Items)
                .ThenInclude(i => i.ProductVariant)
            .FirstOrDefaultAsync(x => x.InvoiceNumber == invoiceNumber);

        return s == null ? null : ToDto(s);
    }

    public async Task<SupplyShipmentDto> CreateShipmentAsync(SupplyShipmentDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.InvoiceNumber))
        {
            dto.InvoiceNumber = await GenerateNextInvoiceNumberAsync(dto.Type);
        }

        decimal subTotal = dto.Items.Sum(i => i.Quantity * i.UnitPrice);
        decimal netTotal = Math.Max(0, subTotal - dto.DiscountAmount + dto.TaxAmount);
        decimal remaining = Math.Max(0, netTotal - dto.PaidAmount);

        PaymentStatus payStatus = remaining == 0 ? PaymentStatus.Paid : (dto.PaidAmount > 0 ? PaymentStatus.Partial : PaymentStatus.Pending);

        var shipment = new SupplyShipment
        {
            Type = dto.Type,
            InvoiceNumber = dto.InvoiceNumber.Trim(),
            PartyName = dto.PartyName.Trim(),
            ContactPhone = dto.ContactPhone?.Trim(),
            CountryOrPort = dto.CountryOrPort?.Trim(),
            OrderDate = dto.OrderDate,
            DueDate = dto.DueDate,
            SubTotal = subTotal,
            DiscountAmount = dto.DiscountAmount,
            TaxAmount = dto.TaxAmount,
            TotalAmount = netTotal,
            PaidAmount = dto.PaidAmount,
            RemainingAmount = remaining,
            PaymentStatus = payStatus,
            ShipmentStatus = dto.ShipmentStatus,
            Notes = dto.Notes?.Trim(),
            AlertThresholdDays = dto.AlertThresholdDays > 0 ? dto.AlertThresholdDays : 3,
            CreatedBy = dto.CreatedBy,
            CreatedAt = DateTime.Now
        };

        foreach (var item in dto.Items)
        {
            var lineTotal = item.Quantity * item.UnitPrice;
            int? variantId = item.ProductVariantId > 0 ? item.ProductVariantId : await EnsureProductVariantAsync(item.ProductId, item.SelectedSize, item.SelectedColor, item.UnitPrice);

            shipment.Items.Add(new SupplyShipmentItem
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductVariantId = variantId,
                SelectedSize = item.SelectedSize,
                SelectedColor = item.SelectedColor,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                TotalPrice = lineTotal
            });

            // Inventory Synchronization
            if (dto.Type == SupplyType.Import && dto.ShipmentStatus != ShipmentStatus.Cancelled)
            {
                // Increment Stock
                await ApplyStockDeltaAsync(item.ProductId, variantId, item.Quantity, isIncrement: true, item.UnitPrice, item.SellingPrice, dto.InvoiceNumber);
            }
            else if (dto.Type == SupplyType.Export && dto.ShipmentStatus != ShipmentStatus.Cancelled)
            {
                // Decrement Stock
                await ApplyStockDeltaAsync(item.ProductId, variantId, item.Quantity, isIncrement: false, null, null, dto.InvoiceNumber);
            }
        }

        // Add Initial History Log if payment occurred or created
        shipment.HistoryLogs.Add(new SupplyHistoryLog
        {
            Type = dto.Type,
            InvoiceNumber = shipment.InvoiceNumber,
            PartyName = shipment.PartyName,
            TotalAmount = netTotal,
            PaidAmount = dto.PaidAmount,
            RemainingAmount = remaining,
            Status = dto.PaidAmount > 0 ? (remaining == 0 ? "Fully Cleared" : "Initial Payment") : "Shipment Created",
            HandledBy = dto.CreatedBy,
            Notes = dto.Notes,
            LoggedAt = DateTime.Now
        });

        _context.SupplyShipments.Add(shipment);
        await _context.SaveChangesAsync();

        return ToDto(shipment);
    }

    public async Task<SupplyShipmentDto> UpdateShipmentAsync(SupplyShipmentDto dto)
    {
        var shipment = await _context.SupplyShipments
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == dto.Id) ?? throw new KeyNotFoundException("Shipment not found.");

        // Reverse old inventory if previous shipment was active
        if (shipment.ShipmentStatus != ShipmentStatus.Cancelled)
        {
            foreach (var oldItem in shipment.Items)
            {
                if (shipment.Type == SupplyType.Import)
                    await ApplyStockDeltaAsync(oldItem.ProductId, oldItem.ProductVariantId, oldItem.Quantity, isIncrement: false, null);
                else
                    await ApplyStockDeltaAsync(oldItem.ProductId, oldItem.ProductVariantId, oldItem.Quantity, isIncrement: true, null);
            }
        }

        _context.SupplyShipmentItems.RemoveRange(shipment.Items);

        decimal subTotal = dto.Items.Sum(i => i.Quantity * i.UnitPrice);
        decimal netTotal = Math.Max(0, subTotal - dto.DiscountAmount + dto.TaxAmount);
        decimal remaining = Math.Max(0, netTotal - dto.PaidAmount);
        PaymentStatus payStatus = remaining == 0 ? PaymentStatus.Paid : (dto.PaidAmount > 0 ? PaymentStatus.Partial : PaymentStatus.Pending);

        shipment.PartyName = dto.PartyName.Trim();
        shipment.ContactPhone = dto.ContactPhone?.Trim();
        shipment.CountryOrPort = dto.CountryOrPort?.Trim();
        shipment.OrderDate = dto.OrderDate;
        shipment.DueDate = dto.DueDate;
        shipment.SubTotal = subTotal;
        shipment.DiscountAmount = dto.DiscountAmount;
        shipment.TaxAmount = dto.TaxAmount;
        shipment.TotalAmount = netTotal;
        shipment.PaidAmount = dto.PaidAmount;
        shipment.RemainingAmount = remaining;
        shipment.PaymentStatus = payStatus;
        shipment.ShipmentStatus = dto.ShipmentStatus;
        shipment.Notes = dto.Notes?.Trim();
        shipment.AlertThresholdDays = dto.AlertThresholdDays > 0 ? dto.AlertThresholdDays : 3;

        foreach (var item in dto.Items)
        {
            var lineTotal = item.Quantity * item.UnitPrice;
            int? variantId = item.ProductVariantId > 0 ? item.ProductVariantId : await EnsureProductVariantAsync(item.ProductId, item.SelectedSize, item.SelectedColor, item.UnitPrice);

            shipment.Items.Add(new SupplyShipmentItem
            {
                SupplyShipmentId = shipment.Id,
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductVariantId = variantId,
                SelectedSize = item.SelectedSize,
                SelectedColor = item.SelectedColor,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                TotalPrice = lineTotal
            });

            // Apply new inventory if updated shipment is active
            if (dto.ShipmentStatus != ShipmentStatus.Cancelled)
            {
                if (shipment.Type == SupplyType.Import)
                    await ApplyStockDeltaAsync(item.ProductId, variantId, item.Quantity, isIncrement: true, item.UnitPrice, item.SellingPrice);
                else
                    await ApplyStockDeltaAsync(item.ProductId, variantId, item.Quantity, isIncrement: false, null, null);
            }
        }

        await _context.SaveChangesAsync();
        return ToDto(shipment);
    }

    public async Task<bool> DeleteShipmentAsync(int id)
    {
        var shipment = await _context.SupplyShipments
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (shipment == null) return false;

        // Reverse stock before deletion
        if (shipment.ShipmentStatus != ShipmentStatus.Cancelled)
        {
            foreach (var item in shipment.Items)
            {
                if (shipment.Type == SupplyType.Import)
                    await ApplyStockDeltaAsync(item.ProductId, item.ProductVariantId, item.Quantity, isIncrement: false, null);
                else
                    await ApplyStockDeltaAsync(item.ProductId, item.ProductVariantId, item.Quantity, isIncrement: true, null);
            }
        }

        _context.SupplyShipments.Remove(shipment);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RecordPaymentAsync(int shipmentId, decimal amountPaid, string? handledBy, string? notes)
    {
        if (amountPaid <= 0) return false;

        var shipment = await _context.SupplyShipments.FirstOrDefaultAsync(s => s.Id == shipmentId);
        if (shipment == null) return false;

        shipment.PaidAmount += amountPaid;
        shipment.RemainingAmount = Math.Max(0, shipment.TotalAmount - shipment.PaidAmount);
        shipment.PaymentStatus = shipment.RemainingAmount == 0 ? PaymentStatus.Paid : PaymentStatus.Partial;

        var log = new SupplyHistoryLog
        {
            SupplyShipmentId = shipment.Id,
            Type = shipment.Type,
            InvoiceNumber = shipment.InvoiceNumber,
            PartyName = shipment.PartyName,
            TotalAmount = shipment.TotalAmount,
            PaidAmount = amountPaid,
            RemainingAmount = shipment.RemainingAmount,
            Status = shipment.RemainingAmount == 0 ? "Fully Cleared" : "Partial Payment",
            HandledBy = handledBy,
            Notes = notes,
            LoggedAt = DateTime.Now
        };

        _context.SupplyHistoryLogs.Add(log);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<List<SupplyHistoryLogDto>> GetHistoryLogsAsync(SupplyType? type = null, DateTime? from = null, DateTime? to = null)
    {
        var query = _context.SupplyHistoryLogs.AsNoTracking();

        if (type.HasValue)
        {
            query = query.Where(l => l.Type == type.Value);
        }

        if (from.HasValue)
        {
            var start = from.Value.Date;
            query = query.Where(l => l.LoggedAt >= start);
        }

        if (to.HasValue)
        {
            var end = to.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(l => l.LoggedAt <= end);
        }

        var list = await query.OrderByDescending(l => l.LoggedAt).ToListAsync();
        return list.Select(l => new SupplyHistoryLogDto
        {
            Id = l.Id,
            SupplyShipmentId = l.SupplyShipmentId,
            Type = l.Type,
            InvoiceNumber = l.InvoiceNumber,
            PartyName = l.PartyName,
            TotalAmount = l.TotalAmount,
            PaidAmount = l.PaidAmount,
            RemainingAmount = l.RemainingAmount,
            Status = l.Status,
            HandledBy = l.HandledBy,
            Notes = l.Notes,
            LoggedAt = l.LoggedAt
        }).ToList();
    }

    public async Task<List<SupplyShipmentDto>> GetDueAlertShipmentsAsync(SupplyType? type = null)
    {
        var today = DateTime.Today;
        var query = _context.SupplyShipments
            .Include(s => s.Items)
            .Where(s => s.RemainingAmount > 0 && s.DueDate.HasValue && s.ShipmentStatus != ShipmentStatus.Cancelled)
            .AsNoTracking();

        if (type.HasValue)
        {
            query = query.Where(s => s.Type == type.Value);
        }

        var allPendingWithDue = await query.ToListAsync();
        var alertList = allPendingWithDue
            .Where(s => (s.DueDate!.Value.Date - today).TotalDays <= s.AlertThresholdDays)
            .OrderBy(s => s.DueDate)
            .Select(ToDto)
            .ToList();

        return alertList;
    }

    public async Task<string> GenerateNextInvoiceNumberAsync(SupplyType type)
    {
        string prefix = type == SupplyType.Import ? "IMP" : "EXP";
        string datePart = DateTime.Today.ToString("yyyyMMdd");
        string basePrefix = $"{prefix}-{datePart}-";

        var countToday = await _context.SupplyShipments
            .CountAsync(s => s.InvoiceNumber.StartsWith(basePrefix));

        return $"{basePrefix}{(countToday + 1):D4}";
    }

    private async Task<int?> EnsureProductVariantAsync(int productId, string? size, string? color, decimal? unitPrice)
    {
        if (productId <= 0) return null;
        if (string.IsNullOrWhiteSpace(size) && string.IsNullOrWhiteSpace(color)) return null;

        var cleanSize = string.IsNullOrWhiteSpace(size) ? null : size.Trim();
        var cleanColor = string.IsNullOrWhiteSpace(color) ? null : color.Trim();

        var variant = await _context.ProductVariants
            .FirstOrDefaultAsync(v => v.ProductId == productId && v.Size == cleanSize && v.Color == cleanColor);

        if (variant == null)
        {
            variant = new ProductVariant
            {
                ProductId = productId,
                Size = cleanSize,
                Color = cleanColor,
                Sku = $"{productId}-{(cleanSize ?? "STD")}-{(cleanColor ?? "DEF")}".Replace(" ", "").ToUpperInvariant(),
                CurrentStock = 0,
                MinimumStock = 2,
                PurchasePrice = unitPrice,
                IsActive = true,
                CreatedAt = DateTime.Now
            };
            _context.ProductVariants.Add(variant);
            await _context.SaveChangesAsync();
        }

        return variant.Id;
    }

    private async Task ApplyStockDeltaAsync(int productId, int? variantId, int quantity, bool isIncrement, decimal? unitPrice, decimal? sellingPrice = null, string? invoiceNumber = null)
    {
        var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product != null)
        {
            int sBefore = product.CurrentStock;
            if (isIncrement)
            {
                product.CurrentStock += quantity;
                if (unitPrice.HasValue && unitPrice.Value > 0)
                {
                    product.PurchasePrice = unitPrice.Value;
                }
                if (sellingPrice.HasValue && sellingPrice.Value > 0)
                {
                    product.SellingPrice = sellingPrice.Value;
                }
            }
            else
            {
                product.CurrentStock = Math.Max(0, product.CurrentStock - quantity);
            }

            string refText = !string.IsNullOrWhiteSpace(invoiceNumber)
                ? (isIncrement ? $"SUPPLY IMPORT ({invoiceNumber})" : $"SUPPLY EXPORT ({invoiceNumber})")
                : (isIncrement ? "SUPPLY IMPORT" : "SUPPLY EXPORT");

            _context.Inventories.Add(new Inventory
            {
                ProductId = product.Id,
                MovementType = isIncrement ? StockMovementType.StockIn : StockMovementType.StockOut,
                Quantity = quantity,
                StockBefore = sBefore,
                StockAfter = product.CurrentStock,
                Reference = refText,
                CreatedAt = DateTime.Now
            });
        }

        if (variantId.HasValue && variantId.Value > 0)
        {
            var variant = await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId.Value);
            if (variant != null)
            {
                if (isIncrement)
                {
                    variant.CurrentStock += quantity;
                    if (unitPrice.HasValue && unitPrice.Value > 0)
                    {
                        variant.PurchasePrice = unitPrice.Value;
                    }
                }
                else
                {
                    variant.CurrentStock = Math.Max(0, variant.CurrentStock - quantity);
                }
            }
        }
    }

    private static SupplyShipmentDto ToDto(SupplyShipment s) => new()
    {
        Id = s.Id,
        Type = s.Type,
        InvoiceNumber = s.InvoiceNumber,
        PartyName = s.PartyName,
        ContactPhone = s.ContactPhone,
        CountryOrPort = s.CountryOrPort,
        OrderDate = s.OrderDate,
        DueDate = s.DueDate,
        SubTotal = s.SubTotal,
        DiscountAmount = s.DiscountAmount,
        TaxAmount = s.TaxAmount,
        TotalAmount = s.TotalAmount,
        PaidAmount = s.PaidAmount,
        RemainingAmount = s.RemainingAmount,
        PaymentStatus = s.PaymentStatus,
        ShipmentStatus = s.ShipmentStatus,
        Notes = s.Notes,
        AlertThresholdDays = s.AlertThresholdDays,
        CreatedBy = s.CreatedBy,
        CreatedAt = s.CreatedAt,
        Items = s.Items.Select(i => new SupplyShipmentItemDto
        {
            Id = i.Id,
            SupplyShipmentId = i.SupplyShipmentId,
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            ProductVariantId = i.ProductVariantId,
            SelectedSize = i.SelectedSize,
            SelectedColor = i.SelectedColor,
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice,
            TotalPrice = i.TotalPrice
        }).ToList()
    };
}
