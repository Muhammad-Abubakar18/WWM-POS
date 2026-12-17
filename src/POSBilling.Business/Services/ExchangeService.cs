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
using POSBilling.Data.Repositories;

namespace POSBilling.Business.Services;

public class ExchangeService : IExchangeService
{
    private readonly IExchangeRepository _exchangeRepo;
    private readonly IProductRepository _productRepo;
    private readonly POSBillingDbContext _context;

    public ExchangeService(IExchangeRepository exchangeRepo, IProductRepository productRepo, POSBillingDbContext context)
    {
        _exchangeRepo = exchangeRepo;
        _productRepo = productRepo;
        _context = context;
    }

    public async Task<IEnumerable<ExchangeDto>> GetAllAsync()
    {
        var exchanges = await _exchangeRepo.GetAllAsync();
        return exchanges.Select(ToDto);
    }

    public async Task<ExchangeDto?> GetByIdAsync(int id)
    {
        var e = await _exchangeRepo.GetByIdAsync(id);
        return e is null ? null : ToDto(e);
    }

    public async Task<IEnumerable<ExchangeDto>> GetByCustomerAsync(int customerId)
    {
        var exchanges = await _exchangeRepo.GetByCustomerAsync(customerId);
        return exchanges.Select(ToDto);
    }

    public async Task<ExchangeDto> ProcessReturnAsync(int originalSaleItemId, int originalProductId, int? customerId, int? userId, int quantity, decimal originalUnitPrice, string? notes = null)
    {
        return await ProcessExchangeAsync(new CreateExchangeDto(
            OriginalSaleItemId: originalSaleItemId,
            OriginalProductId: originalProductId,
            NewProductId: originalProductId,
            CustomerId: customerId,
            UserId: userId,
            Quantity: quantity,
            OriginalUnitPrice: originalUnitPrice,
            NewUnitPrice: 0,
            Notes: string.IsNullOrWhiteSpace(notes) ? "Return & Cash Refund" : notes
        ));
    }

    public async Task<ExchangeDto> ProcessExchangeAsync(CreateExchangeDto dto)
    {
        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
        // 1. Validate / find original product (including inactive or soft-deleted products)
        var originalProduct = await _productRepo.GetByIdIncludingInactiveAsync(dto.OriginalProductId)
            ?? await _context.Products.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == dto.OriginalProductId);

        bool isReturnOnly = dto.NewProductId == 0 || (dto.NewProductId == dto.OriginalProductId && dto.NewUnitPrice == 0);

        // 2. Restore stock for original product (and reactivate so store has it back in active inventory)
        if (originalProduct != null)
        {
            int sBefore = originalProduct.CurrentStock;
            if (!originalProduct.IsActive)
            {
                // Product was deleted (stock 0) — the returned items become the exact physical stock in store
                originalProduct.CurrentStock = dto.Quantity;
                originalProduct.IsActive = true;
            }
            else
            {
                // Product is already active — add returned items to current inventory
                originalProduct.CurrentStock += dto.Quantity;
            }

            originalProduct.UpdatedAt = DateTime.Now;
            await _productRepo.UpdateAsync(originalProduct);

            _context.Inventories.Add(new Inventory
            {
                ProductId = originalProduct.Id,
                MovementType = StockMovementType.SaleReturn,
                Quantity = dto.Quantity,
                StockBefore = sBefore,
                StockAfter = originalProduct.CurrentStock,
                Reference = isReturnOnly ? $"RETURN & REFUND ({originalProduct.Name})" : $"EXCHANGE RETURN ({originalProduct.Name})",
                UserId = dto.UserId,
                CreatedAt = DateTime.Now
            });
        }

        // 3. Restore variant stock if applicable
        if (dto.OriginalSaleItemId > 0)
        {
            var saleItemForVariant = await _context.SaleItems
                .FirstOrDefaultAsync(si => si.Id == dto.OriginalSaleItemId);

            if (saleItemForVariant?.ProductVariantId.HasValue == true && saleItemForVariant.ProductVariantId.Value > 0)
            {
                var variant = await _context.ProductVariants
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(v => v.Id == saleItemForVariant.ProductVariantId.Value);

                if (variant != null)
                {
                    if (!variant.IsActive)
                    {
                        variant.CurrentStock = dto.Quantity;
                        variant.IsActive = true;
                    }
                    else
                    {
                        variant.CurrentStock += dto.Quantity;
                    }
                    await _context.SaveChangesAsync();
                }
            }
        }

        decimal priceDiff;
        int newProdId;

        if (isReturnOnly)
        {
            // Pure Return & Cash Refund
            newProdId = dto.OriginalProductId;
            priceDiff = -1 * (dto.OriginalUnitPrice * dto.Quantity); // Negative means Store Refunds Customer

            // Update parent Sale status to Returned so Gross Sales and Sales History accurately reflect the return!
            var saleItem = await _context.SaleItems
                .Include(si => si.Sale)
                .ThenInclude(s => s!.SaleItems)
                .FirstOrDefaultAsync(si => si.Id == dto.OriginalSaleItemId);

            if (saleItem?.Sale != null)
            {
                var sale = saleItem.Sale;
                int totalSoldQty = sale.SaleItems.Sum(si => si.Quantity);

                if (dto.Quantity >= totalSoldQty || sale.SaleItems.Count <= 1)
                {
                    sale.Status = SaleStatus.Returned;
                }
                else
                {
                    // Proportionally reduce SaleItem quantity, TotalPrice, and TotalCost to prevent COGS drift
                    int origItemQty = Math.Max(1, saleItem.Quantity);
                    int returnQty = Math.Min(dto.Quantity, origItemQty);
                    decimal remainingRatio = (decimal)(origItemQty - returnQty) / origItemQty;

                    saleItem.Quantity = Math.Max(0, origItemQty - returnQty);
                    saleItem.TotalPrice = Math.Round(saleItem.TotalPrice * remainingRatio, 2);
                    saleItem.TotalCost = Math.Round(saleItem.TotalCost * remainingRatio, 2);

                    decimal refundAmt = dto.OriginalUnitPrice * returnQty;
                    sale.TotalAmount = Math.Max(0, sale.TotalAmount - refundAmt);
                    sale.SubTotal = Math.Max(0, sale.SubTotal - refundAmt);
                    sale.PaidAmount = Math.Min(sale.PaidAmount, sale.TotalAmount);

                    if (sale.TotalAmount <= 0 || sale.SaleItems.All(si => si.Quantity <= 0))
                    {
                        sale.Status = SaleStatus.Returned;
                    }
                }
                await _context.SaveChangesAsync();
            }
        }
        else
        {
            // Product Exchange / Swap
            var newProduct = await _productRepo.GetByIdAsync(dto.NewProductId)
                ?? throw new KeyNotFoundException($"Replacement product {dto.NewProductId} not found.");

            if (newProduct.CurrentStock < dto.Quantity)
                throw new InvalidOperationException(
                    $"Insufficient stock for '{newProduct.Name}'. Available: {newProduct.CurrentStock}");

            if (newProduct.PurchasePrice > 0 && dto.NewUnitPrice < newProduct.PurchasePrice)
                throw new InvalidOperationException(
                    $"Replacement unit price ({dto.NewUnitPrice}) for '{newProduct.Name}' cannot be less than purchase price ({newProduct.PurchasePrice}).");

            // Deduct stock for new item (being given to customer)
            int newSBefore = newProduct.CurrentStock;
            newProduct.CurrentStock -= dto.Quantity;
            await _productRepo.UpdateAsync(newProduct);

            _context.Inventories.Add(new Inventory
            {
                ProductId = newProduct.Id,
                MovementType = StockMovementType.StockOut,
                Quantity = dto.Quantity,
                StockBefore = newSBefore,
                StockAfter = newProduct.CurrentStock,
                Reference = $"EXCHANGE REPLACEMENT ({newProduct.Name})",
                UserId = dto.UserId,
                CreatedAt = DateTime.Now
            });

            newProdId = newProduct.Id;
            priceDiff = (dto.NewUnitPrice - dto.OriginalUnitPrice) * dto.Quantity;
        }

        var exchange = new Exchange
        {
            OriginalSaleItemId = dto.OriginalSaleItemId,
            OriginalProductId = dto.OriginalProductId,
            NewProductId = newProdId,
            CustomerId = dto.CustomerId,
            UserId = dto.UserId,
            Quantity = dto.Quantity,
            OriginalUnitPrice = dto.OriginalUnitPrice,
            NewUnitPrice = isReturnOnly ? 0 : dto.NewUnitPrice,
            PriceDifference = priceDiff,
            Notes = dto.Notes,
            ExchangeDate = DateTime.Now
        };

        await _exchangeRepo.AddAsync(exchange);
        if (transaction != null) await transaction.CommitAsync();
        return ToDto(exchange);
        }
        catch
        {
            if (transaction != null) await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<List<ExchangeDto>> ProcessMultiExchangeAsync(CreateMultiExchangeDto dto)
    {
        if (dto.ReplacementItems == null || dto.ReplacementItems.Count == 0)
        {
            throw new InvalidOperationException("Please select at least one replacement product.");
        }

        // 1. Validate / find original product (including inactive or soft-deleted)
        var originalProduct = await _productRepo.GetByIdIncludingInactiveAsync(dto.OriginalProductId)
            ?? await _context.Products.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == dto.OriginalProductId);

        // 2. Restore stock for original returned product (and reactivate)
        if (originalProduct != null)
        {
            int sBefore = originalProduct.CurrentStock;
            if (!originalProduct.IsActive)
            {
                originalProduct.CurrentStock = dto.ReturnQuantity;
                originalProduct.IsActive = true;
            }
            else
            {
                originalProduct.CurrentStock += dto.ReturnQuantity;
            }

            originalProduct.UpdatedAt = DateTime.Now;
            await _productRepo.UpdateAsync(originalProduct);

            _context.Inventories.Add(new Inventory
            {
                ProductId = originalProduct.Id,
                MovementType = StockMovementType.SaleReturn,
                Quantity = dto.ReturnQuantity,
                StockBefore = sBefore,
                StockAfter = originalProduct.CurrentStock,
                Reference = $"MULTI-EXCHANGE RETURN ({originalProduct.Name})",
                UserId = dto.UserId,
                CreatedAt = DateTime.Now
            });
        }

        // 3. Restore variant stock if applicable
        if (dto.OriginalSaleItemId > 0)
        {
            var saleItemForVariant = await _context.SaleItems
                .FirstOrDefaultAsync(si => si.Id == dto.OriginalSaleItemId);

            if (saleItemForVariant?.ProductVariantId.HasValue == true && saleItemForVariant.ProductVariantId.Value > 0)
            {
                var variant = await _context.ProductVariants
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(v => v.Id == saleItemForVariant.ProductVariantId.Value);

                if (variant != null)
                {
                    if (!variant.IsActive)
                    {
                        variant.CurrentStock = dto.ReturnQuantity;
                        variant.IsActive = true;
                    }
                    else
                    {
                        variant.CurrentStock += dto.ReturnQuantity;
                    }
                    await _context.SaveChangesAsync();
                }
            }
        }

        // 4. Process each replacement item
        var results = new List<ExchangeDto>();
        decimal totalReturnValue = dto.OriginalUnitPrice * dto.ReturnQuantity;
        decimal totalReplacementValue = dto.ReplacementItems.Sum(r => r.UnitPrice * r.Quantity);
        decimal totalNetDiff = totalReplacementValue - totalReturnValue;

        for (int i = 0; i < dto.ReplacementItems.Count; i++)
        {
            var rep = dto.ReplacementItems[i];
            var newProduct = await _productRepo.GetByIdAsync(rep.ProductId)
                ?? throw new KeyNotFoundException($"Replacement product {rep.ProductId} ('{rep.ProductName}') not found.");

            if (newProduct.CurrentStock < rep.Quantity)
            {
                throw new InvalidOperationException($"Insufficient stock for '{newProduct.Name}'. Available: {newProduct.CurrentStock}, Requested: {rep.Quantity}");
            }

            if (newProduct.PurchasePrice > 0 && rep.UnitPrice < newProduct.PurchasePrice)
            {
                throw new InvalidOperationException($"Replacement unit price ({rep.UnitPrice}) for '{newProduct.Name}' cannot be less than purchase price ({newProduct.PurchasePrice}).");
            }

            // Deduct stock for new product
            int newSBefore = newProduct.CurrentStock;
            newProduct.CurrentStock -= rep.Quantity;
            await _productRepo.UpdateAsync(newProduct);

            _context.Inventories.Add(new Inventory
            {
                ProductId = newProduct.Id,
                MovementType = StockMovementType.StockOut,
                Quantity = rep.Quantity,
                StockBefore = newSBefore,
                StockAfter = newProduct.CurrentStock,
                Reference = $"MULTI-EXCHANGE REPLACEMENT ({newProduct.Name})",
                UserId = dto.UserId,
                CreatedAt = DateTime.Now
            });

            decimal lineTotal = rep.UnitPrice * rep.Quantity;

            string itemNotes = string.IsNullOrWhiteSpace(dto.Notes)
                ? $"Multi-Item Exchange: Swapped {dto.ReturnQuantity}x {originalProduct?.Name ?? "Item"} for {dto.ReplacementItems.Count} replacement item(s)"
                : dto.Notes.Trim();

            var exchange = new Exchange
            {
                OriginalSaleItemId = dto.OriginalSaleItemId,
                OriginalProductId = dto.OriginalProductId,
                NewProductId = newProduct.Id,
                CustomerId = dto.CustomerId,
                UserId = dto.UserId,
                Quantity = rep.Quantity,
                OriginalUnitPrice = dto.OriginalUnitPrice,
                NewUnitPrice = rep.UnitPrice,
                PriceDifference = (i == 0) ? totalNetDiff : lineTotal,
                Notes = itemNotes,
                ExchangeDate = DateTime.Now
            };

            await _exchangeRepo.AddAsync(exchange);
            results.Add(ToDto(exchange));
        }

        return results;
    }

    private static ExchangeDto ToDto(Exchange e) => new(
        e.Id,
        e.OriginalSaleItemId,
        e.OriginalProductId,
        e.OriginalProduct?.Name ?? (e.OriginalProductId > 0 ? $"Product #{e.OriginalProductId}" : string.Empty),
        e.NewProductId,
        e.NewProduct?.Name ?? (e.NewProductId > 0 ? (e.NewProductId == e.OriginalProductId ? (e.OriginalProduct?.Name ?? $"Product #{e.OriginalProductId}") : $"Product #{e.NewProductId}") : string.Empty),
        e.CustomerId,
        e.Customer?.Name,
        e.Quantity,
        e.OriginalUnitPrice,
        e.NewUnitPrice,
        e.PriceDifference,
        e.Notes,
        e.ExchangeDate
    );
}
