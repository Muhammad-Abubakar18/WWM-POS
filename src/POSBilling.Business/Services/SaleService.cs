using System.IO;
using POSBilling.Business.DTOs;
using POSBilling.Business.Helpers;
using POSBilling.Business.Interfaces;
using POSBilling.Business.Mappers;
using POSBilling.Common.Enums;
using POSBilling.Common.Helpers;
using POSBilling.Common.Utilities;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using POSBilling.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Business.Services;

public class SaleService : ISaleService
{
    private readonly ISaleRepository _saleRepo;
    private readonly IProductRepository _productRepo;
    private readonly POSBillingDbContext _context;

    public SaleService(ISaleRepository saleRepo, IProductRepository productRepo, POSBillingDbContext context)
    {
        _saleRepo = saleRepo;
        _productRepo = productRepo;
        _context = context;
    }

    public async Task<SaleDto> CreateSaleAsync(CreateSaleDto dto)
    {
        if (dto.Items == null || dto.Items.Count == 0)
            throw new InvalidOperationException("Sale must contain at least one item.");
        if (dto.DiscountAmount < 0)
            throw new InvalidOperationException("Discount amount cannot be negative.");
        if (dto.ReturnAmount < 0)
            throw new InvalidOperationException("Return amount cannot be negative.");
        if (dto.PreviousPendingAmount < 0)
            throw new InvalidOperationException("Previous pending amount cannot be negative.");
        if (dto.TaxPercent < 0)
            throw new InvalidOperationException("Tax percent cannot be negative.");
        if (dto.PaidAmount < 0)
            throw new InvalidOperationException("Paid amount cannot be negative.");

        foreach (var item in dto.Items)
        {
            if (item.Quantity <= 0)
                throw new InvalidOperationException("Item quantity must be greater than zero.");
            if (item.UnitPrice < 0)
                throw new InvalidOperationException("Item unit price cannot be negative.");
            if (item.DiscountPercent < 0 || item.DiscountPercent > 100)
                throw new InvalidOperationException("Item discount percent must be between 0 and 100.");
        }

        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
        // Calculate totals
        decimal subTotal = 0m;
        var saleItems = new List<SaleItem>();

        foreach (var item in dto.Items)
        {
            if (item.IsOutsourced)
            {
                var lineTotal = item.UnitPrice * item.Quantity;
                lineTotal -= lineTotal * item.DiscountPercent / 100;
                subTotal += lineTotal;

                decimal outsourceUnitCost = item.UnitCost;
                decimal outsourceTotalCost = outsourceUnitCost * item.Quantity;
                bool isCostSettled = item.IsCostSettled || (outsourceUnitCost > 0);

                saleItems.Add(new SaleItem
                {
                    ProductId = null,
                    ProductVariantId = null,
                    SelectedSize = null,
                    SelectedColor = null,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    UnitCost = Math.Round(outsourceUnitCost, 2),
                    TotalCost = Math.Round(outsourceTotalCost, 2),
                    DiscountPercent = item.DiscountPercent,
                    TotalPrice = lineTotal,
                    WarrantyDays = null,
                    WarrantyExpiresAt = null,
                    IsOutsourced = true,
                    OutsourceItemName = item.OutsourceItemName ?? "Arranged Item",
                    OutsourceSupplier = item.OutsourceSupplier,
                    IsCostSettled = isCostSettled
                });
                continue;
            }

            var product = await _productRepo.GetByIdAsync(item.ProductId ?? 0)
                ?? throw new KeyNotFoundException($"Product {item.ProductId} not found.");

            var activeVariants = product.ProductVariants?.Where(v => v.IsActive).ToList()
                ?? await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();

            bool hasVariants = activeVariants.Count > 0;
            if (hasVariants)
            {
                // Synchronize parent product stock with active variants sum
                product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
            }

            bool isVariantSale = (item.VariantBreakdown != null && item.VariantBreakdown.Count > 0)
                                 || (item.ProductVariantId.HasValue && item.ProductVariantId.Value > 0);

            if (!isVariantSale)
            {
                if (product.CurrentStock < item.Quantity)
                    throw new InvalidOperationException($"Insufficient stock for '{product.Name}'. Available in stock: {product.CurrentStock}, requested: {item.Quantity}.");
            }

            decimal purchaseFloor = product.PurchasePrice;
            if (item.ProductVariantId.HasValue && item.ProductVariantId.Value > 0)
            {
                var v = activeVariants.FirstOrDefault(pv => pv.Id == item.ProductVariantId.Value)
                    ?? await _context.ProductVariants.FirstOrDefaultAsync(pv => pv.Id == item.ProductVariantId.Value);
                if (v != null && v.PurchasePrice is > 0)
                {
                    purchaseFloor = v.PurchasePrice.Value;
                }
            }

            if (purchaseFloor > 0 && item.UnitPrice < purchaseFloor)
            {
                throw new InvalidOperationException($"Unit price ({item.UnitPrice}) for '{product.Name}' cannot be less than purchase price ({purchaseFloor}).");
            }

            if (item.VariantBreakdown != null && item.VariantBreakdown.Count > 0)
            {
                foreach (var vb in item.VariantBreakdown)
                {
                    var variant = activeVariants.FirstOrDefault(v => v.Id == vb.ProductVariantId)
                        ?? await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == vb.ProductVariantId && v.ProductId == item.ProductId);
                    if (variant != null)
                    {
                        decimal vPurchaseFloor = variant.PurchasePrice is > 0 ? variant.PurchasePrice.Value : product.PurchasePrice;
                        if (vPurchaseFloor > 0 && vb.UnitPrice < vPurchaseFloor)
                        {
                            var vLabel = $"{product.Name} ({(variant.Color ?? "")} {(variant.Size ?? "")})".Trim();
                            throw new InvalidOperationException($"Unit price ({vb.UnitPrice}) for variant '{vLabel}' cannot be less than purchase price ({vPurchaseFloor}).");
                        }

                        if (variant.CurrentStock < vb.Quantity)
                        {
                            var vLabel = $"{product.Name} ({(variant.Color ?? "")} {(variant.Size ?? "")})".Trim();
                            throw new InvalidOperationException($"Insufficient stock for variant '{vLabel}'. Available in stock: {variant.CurrentStock}.");
                        }
                        variant.CurrentStock -= vb.Quantity;

                        var vRef = string.Join(" ", new[] { variant.Color, variant.Size }.Where(s => !string.IsNullOrWhiteSpace(s)));
                        var refText = !string.IsNullOrWhiteSpace(vRef) ? $"SALE ({vRef})" : "SALE";

                        _context.Inventories.Add(new Inventory
                        {
                            ProductId = item.ProductId ?? 0,
                            MovementType = StockMovementType.StockOut,
                            Quantity = vb.Quantity,
                            StockBefore = product.CurrentStock,
                            StockAfter = product.CurrentStock - vb.Quantity,
                            Reference = refText,
                            UserId = dto.UserId,
                            CreatedAt = DateTime.Now
                        });
                    }
                }
            }
            else if (item.ProductVariantId.HasValue && item.ProductVariantId.Value > 0)
            {
                var variant = activeVariants.FirstOrDefault(v => v.Id == item.ProductVariantId.Value)
                    ?? await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == item.ProductVariantId.Value && v.ProductId == item.ProductId);
                if (variant != null)
                {
                    if (variant.CurrentStock < item.Quantity)
                    {
                        var vLabel = $"{product.Name} ({(variant.Color ?? "")} {(variant.Size ?? "")})".Trim();
                        throw new InvalidOperationException($"Insufficient stock for variant '{vLabel}'. Available in stock: {variant.CurrentStock}.");
                    }
                    variant.CurrentStock -= item.Quantity;

                    var vRef = string.Join(" ", new[] { variant.Color, variant.Size }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    var refText = !string.IsNullOrWhiteSpace(vRef) ? $"SALE ({vRef})" : "SALE";

                    _context.Inventories.Add(new Inventory
                    {
                        ProductId = item.ProductId ?? 0,
                        MovementType = StockMovementType.StockOut,
                        Quantity = item.Quantity,
                        StockBefore = product.CurrentStock,
                        StockAfter = product.CurrentStock - item.Quantity,
                        Reference = refText,
                        UserId = dto.UserId,
                        CreatedAt = DateTime.Now
                    });
                }
            }
            else
            {
                _context.Inventories.Add(new Inventory
                {
                    ProductId = item.ProductId ?? 0,
                    MovementType = StockMovementType.StockOut,
                    Quantity = item.Quantity,
                    StockBefore = product.CurrentStock,
                    StockAfter = product.CurrentStock - item.Quantity,
                    Reference = "SALE",
                    UserId = dto.UserId,
                    CreatedAt = DateTime.Now
                });
            }

            var lineTotalNormal = item.UnitPrice * item.Quantity;
            lineTotalNormal -= lineTotalNormal * item.DiscountPercent / 100;
            subTotal += lineTotalNormal;

            var warrantyExpiry = (product.WarrantyDays.HasValue && product.WarrantyDays > 0)
                ? (DateTime?)DateTime.Now.AddDays(product.WarrantyDays.Value)
                : null;

            // Precision cost snapshotting
            decimal unitCost = 0m;
            decimal totalItemCost = 0m;

            if (item.VariantBreakdown != null && item.VariantBreakdown.Count > 0)
            {
                foreach (var vb in item.VariantBreakdown)
                {
                    var variant = await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == vb.ProductVariantId);
                    decimal vCost = CostCalculator.CalculateVariantCost(product.PurchasePrice, product.Unit, variant?.Size ?? vb.Size, variant?.PurchasePrice);
                    totalItemCost += vCost * vb.Quantity;
                }
                unitCost = item.Quantity > 0 ? (totalItemCost / item.Quantity) : totalItemCost;
            }
            else if (item.ProductVariantId.HasValue && item.ProductVariantId.Value > 0)
            {
                var variant = await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == item.ProductVariantId.Value);
                unitCost = CostCalculator.CalculateVariantCost(product.PurchasePrice, product.Unit, variant?.Size ?? item.SelectedSize, variant?.PurchasePrice);
                totalItemCost = unitCost * item.Quantity;
            }
            else
            {
                totalItemCost = CostCalculator.CalculateHistoricalItemCost(new SaleItem { SelectedSize = item.SelectedSize, Quantity = item.Quantity }, product);
                unitCost = item.Quantity > 0 ? (totalItemCost / item.Quantity) : product.PurchasePrice;
            }

            saleItems.Add(new SaleItem
            {
                ProductId = item.ProductId,
                ProductVariantId = item.ProductVariantId,
                SelectedSize = item.SelectedSize,
                SelectedColor = item.SelectedColor,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                UnitCost = Math.Round(unitCost, 2),
                TotalCost = Math.Round(totalItemCost, 2),
                DiscountPercent = item.DiscountPercent,
                TotalPrice = lineTotalNormal,
                WarrantyDays = product.WarrantyDays,
                WarrantyExpiresAt = warrantyExpiry
            });

            // Deduct stock
            if (hasVariants)
            {
                product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
            }
            else
            {
                product.CurrentStock -= item.Quantity;
            }
            await _productRepo.UpdateAsync(product);
        }

        var discountAmt = dto.DiscountAmount;
        var returnAmt = dto.ReturnAmount;
        var prevPendingAmt = dto.PreviousPendingAmount;
        if (discountAmt > subTotal)
        {
            throw new InvalidOperationException("Discount amount cannot be greater than subtotal.");
        }

        var taxAmt = subTotal * dto.TaxPercent / 100;
        var total = Math.Round(subTotal - discountAmt - returnAmt + taxAmt + prevPendingAmt, 0, MidpointRounding.AwayFromZero);
        
        if (total < 0)
        {
            throw new InvalidOperationException("Total amount cannot be negative. Please check discount or return amount.");
        }
        
        int? customerId = dto.CustomerId;

        if (!customerId.HasValue && (!string.IsNullOrWhiteSpace(dto.CustomerName) || !string.IsNullOrWhiteSpace(dto.CustomerPhone)))
        {
            var phone = dto.CustomerPhone?.Trim() ?? string.Empty;
            var name = dto.CustomerName?.Trim() ?? "Walk-in Customer";

            Customer? existingCustomer = null;
            if (!string.IsNullOrEmpty(phone))
            {
                existingCustomer = await _context.Customers.FirstOrDefaultAsync(c => c.Phone == phone);
            }

            if (existingCustomer == null)
            {
                var newCustomer = new Customer
                {
                    Name = name,
                    Phone = phone,
                    CreatedAt = DateTime.Now
                };
                _context.Customers.Add(newCustomer);
                await _context.SaveChangesAsync();
                customerId = newCustomer.Id;
            }
            else
            {
                customerId = existingCustomer.Id;
            }
        }

        var paid = dto.PaidAmount;
        if (dto.PaymentMethod == PaymentMethod.Split)
        {
            if (dto.CashPaidAmount < 0 || dto.OnlinePaidAmount < 0)
                throw new InvalidOperationException("Cash and Online split amounts cannot be negative.");

            decimal splitSum = dto.CashPaidAmount + dto.OnlinePaidAmount;
            if (splitSum > 0)
                paid = splitSum;

            if (paid < total)
                throw new InvalidOperationException($"Split payment total (PKR {paid:N0}) cannot be less than bill total (PKR {total:N0}).");
        }
        else if (dto.PaymentMethod != PaymentMethod.PayLater && paid <= 0)
        {
            paid = total;
        }

        var change = Math.Max(0, paid - total);
        var saleStatus = (dto.PaymentMethod == PaymentMethod.PayLater) 
            ? ((paid >= total) ? SaleStatus.Completed : SaleStatus.Pending)
            : SaleStatus.Completed;

        bool isOutsourceSale = saleItems.Any(si => si.IsOutsourced);
        bool hasPendingOutsourceCost = saleItems.Any(si => si.IsOutsourced && !si.IsCostSettled);

        var sale = new Sale
        {
            InvoiceNumber = InvoiceNumberGenerator.Generate(),
            SalesmanId = dto.SalesmanId,
            CustomerId = customerId,
            UserId = dto.UserId,
            SaleDate = DateTime.Now,
            SubTotal = subTotal,
            DiscountPercent = 0, // No longer using percent
            DiscountAmount = discountAmt,
            ReturnAmount = returnAmt,
            PreviousPendingAmount = prevPendingAmt,
            TaxPercent = dto.TaxPercent,
            TaxAmount = taxAmt,
            TotalAmount = total,
            PaidAmount = paid,
            ChangeAmount = change,
            PaymentMethod = dto.PaymentMethod,
            OrderType = dto.OrderType,
            Status = saleStatus,
            Notes = dto.Notes,
            HasReceipt = dto.HasReceipt,
            IsOutsourced = isOutsourceSale,
            HasPendingOutsourceCost = hasPendingOutsourceCost,
            SaleItems = saleItems
        };

        if (dto.PaymentMethod == PaymentMethod.Split)
        {
            decimal cashTendered = dto.CashPaidAmount > 0 || dto.OnlinePaidAmount > 0 ? dto.CashPaidAmount : paid;
            decimal onlineTendered = dto.CashPaidAmount > 0 || dto.OnlinePaidAmount > 0 ? dto.OnlinePaidAmount : 0m;
            decimal netCash = Math.Max(0m, cashTendered - change);
            decimal netOnline = Math.Max(0m, Math.Min(onlineTendered, total - netCash));

            sale.Payments = new List<Payment>();
            if (netCash > 0)
            {
                sale.Payments.Add(new Payment
                {
                    Method = PaymentMethod.Cash,
                    Amount = netCash,
                    PaidAt = sale.SaleDate,
                    Reference = $"Split Cash for Inv #{sale.InvoiceNumber}"
                });
            }
            if (netOnline > 0)
            {
                string channel = string.IsNullOrWhiteSpace(dto.OnlinePaymentChannel)
                    ? "Online"
                    : dto.OnlinePaymentChannel.Trim();
                sale.Payments.Add(new Payment
                {
                    Method = PaymentMethod.Card,
                    Amount = netOnline,
                    PaidAt = sale.SaleDate,
                    Reference = $"Split Online ({channel}) for Inv #{sale.InvoiceNumber}"
                });
            }
        }
        else if ((dto.PaymentMethod == PaymentMethod.PayLater || saleStatus == SaleStatus.Pending) && paid > 0)
        {
            decimal effectiveInitialPaid = Math.Min(paid, total);
            if (effectiveInitialPaid > 0)
            {
                sale.Payments = new List<Payment>
                {
                    new Payment
                    {
                        Method = dto.PaymentMethod == PaymentMethod.PayLater ? PaymentMethod.Cash : dto.PaymentMethod,
                        Amount = effectiveInitialPaid,
                        PaidAt = DateTime.Now,
                        Reference = $"Initial down payment for Inv #{sale.InvoiceNumber}"
                    }
                };
            }
        }

        await _saleRepo.AddAsync(sale);
        await _context.SaveChangesAsync();

        if (transaction != null)
        {
            await transaction.CommitAsync();
        }

        if (sale.SalesmanId.HasValue && sale.Salesman == null)
        {
            sale.Salesman = await _context.Salesmen
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == sale.SalesmanId.Value);
        }

        if (sale.CustomerId.HasValue && sale.Customer == null)
        {
            sale.Customer = await _context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == sale.CustomerId.Value);
        }

        var result = ToDto(sale);
        _context.ChangeTracker.Clear();
        return result;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync();
            }
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<SaleDto?> GetByIdAsync(int id)
    {
        var s = await _context.Sales
            .AsNoTracking()
            .Include(x => x.SaleItems)
                .ThenInclude(si => si.Product)
            .Include(x => x.Salesman)
            .Include(x => x.Customer)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id);
        return s is null ? null : ToDto(s);
    }

    public async Task<SaleDto?> GetByInvoiceNumberAsync(string invoiceNumber)
    {
        var s = await _saleRepo.GetByInvoiceNumberAsync(invoiceNumber);
        return s is null ? null : ToDto(s);
    }

    public async Task<IEnumerable<SaleDto>> GetByDateRangeAsync(DateTime from, DateTime to)
    {
        try
        {
            var returnedSaleItemIds = await _context.Exchanges
                .Where(e => e.NewUnitPrice == 0 || e.PriceDifference < 0)
                .Select(e => e.OriginalSaleItemId)
                .ToListAsync();

            if (returnedSaleItemIds.Any())
            {
                var salesToUpdate = await _context.Sales
                    .Include(s => s.SaleItems)
                    .Where(s => s.Status == SaleStatus.Completed && s.SaleItems.Any(si => returnedSaleItemIds.Contains(si.Id)))
                    .ToListAsync();

                if (salesToUpdate.Any())
                {
                    foreach (var s in salesToUpdate)
                    {
                        s.Status = SaleStatus.Returned;
                    }
                    await _context.SaveChangesAsync();
                }
            }
        }
        catch { }

        var sales = await _saleRepo.GetByDateRangeAsync(from, to);
        return sales.Select(ToDto);
    }

    public async Task<bool> CancelSaleAsync(int saleId)
    {
        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var sale = await _saleRepo.GetWithItemsAsync(saleId);
            if (sale == null || sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.Returned)
                return false;

            sale.Status = SaleStatus.Cancelled;

            // Restore stock
            foreach (var item in sale.SaleItems)
            {
                if (item.IsOutsourced || !item.ProductId.HasValue) continue;

                var product = await _productRepo.GetByIdIncludingInactiveAsync(item.ProductId.Value);
                if (product != null)
                {
                    int sBefore = product.CurrentStock;
                    var activeVariants = product.ProductVariants?.Where(v => v.IsActive).ToList()
                        ?? await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();

                    if (item.ProductVariantId.HasValue && item.ProductVariantId.Value > 0)
                    {
                        var variant = activeVariants.FirstOrDefault(v => v.Id == item.ProductVariantId.Value)
                            ?? await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == item.ProductVariantId.Value);
                        if (variant != null)
                        {
                            if (!variant.IsActive)
                            {
                                variant.CurrentStock = item.Quantity;
                                variant.IsActive = true;
                                activeVariants.Add(variant);
                            }
                            else
                            {
                                variant.CurrentStock += item.Quantity;
                            }
                        }
                    }

                    if (!product.IsActive)
                    {
                        product.IsActive = true;
                        product.CurrentStock = activeVariants.Count > 0
                            ? activeVariants.Sum(v => v.CurrentStock)
                            : item.Quantity;
                    }
                    else
                    {
                        product.CurrentStock = activeVariants.Count > 0
                            ? activeVariants.Sum(v => v.CurrentStock)
                            : product.CurrentStock + item.Quantity;
                    }

                    await _productRepo.UpdateAsync(product);

                    _context.Inventories.Add(new Inventory
                    {
                        ProductId = product.Id,
                        MovementType = StockMovementType.StockIn,
                        Quantity = item.Quantity,
                        StockBefore = sBefore,
                        StockAfter = product.CurrentStock,
                        Reference = $"SALE CANCELLED ({sale.InvoiceNumber})",
                        UserId = (sale.UserId.HasValue && sale.UserId.Value > 0) ? sale.UserId.Value : null,
                        CreatedAt = DateTime.Now
                    });
                }
            }

            await _saleRepo.UpdateAsync(sale);
            await _context.SaveChangesAsync();

            if (transaction != null)
            {
                await transaction.CommitAsync();
            }

            _context.ChangeTracker.Clear();
            return true;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync();
            }
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<bool> ReturnSaleAsync(int saleId)
    {
        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var sale = await _saleRepo.GetWithItemsAsync(saleId);
            if (sale == null || sale.Status != SaleStatus.Completed) return false;

            sale.Status = SaleStatus.Returned;

            // Restore stock
            foreach (var item in sale.SaleItems)
            {
                if (item.IsOutsourced || !item.ProductId.HasValue) continue;

                var product = await _productRepo.GetByIdIncludingInactiveAsync(item.ProductId.Value);
                if (product != null)
                {
                    int sBefore = product.CurrentStock;
                    var activeVariants = product.ProductVariants?.Where(v => v.IsActive).ToList()
                        ?? await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();

                    if (item.ProductVariantId.HasValue && item.ProductVariantId.Value > 0)
                    {
                        var variant = activeVariants.FirstOrDefault(v => v.Id == item.ProductVariantId.Value)
                            ?? await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == item.ProductVariantId.Value);
                        if (variant != null)
                        {
                            if (!variant.IsActive)
                            {
                                variant.CurrentStock = item.Quantity;
                                variant.IsActive = true;
                                activeVariants.Add(variant);
                            }
                            else
                            {
                                variant.CurrentStock += item.Quantity;
                            }
                        }
                    }

                    if (!product.IsActive)
                    {
                        product.IsActive = true;
                        product.CurrentStock = activeVariants.Count > 0
                            ? activeVariants.Sum(v => v.CurrentStock)
                            : item.Quantity;
                    }
                    else
                    {
                        product.CurrentStock = activeVariants.Count > 0
                            ? activeVariants.Sum(v => v.CurrentStock)
                            : product.CurrentStock + item.Quantity;
                    }

                    await _productRepo.UpdateAsync(product);

                    _context.Inventories.Add(new Inventory
                    {
                        ProductId = product.Id,
                        MovementType = StockMovementType.SaleReturn,
                        Quantity = item.Quantity,
                        StockBefore = sBefore,
                        StockAfter = product.CurrentStock,
                        Reference = $"SALE FULL RETURN ({sale.InvoiceNumber})",
                        UserId = (sale.UserId.HasValue && sale.UserId.Value > 0) ? sale.UserId.Value : null,
                        CreatedAt = DateTime.Now
                    });
                }
            }

            await _saleRepo.UpdateAsync(sale);
            await _context.SaveChangesAsync();

            if (transaction != null)
            {
                await transaction.CommitAsync();
            }

            _context.ChangeTracker.Clear();
            return true;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync();
            }
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task DeleteSalesAsync(DateTime fromDate, DateTime toDate, bool restoreStock = false)
    {
        var sales = await _context.Sales
            .Include(s => s.SaleItems)
            .Where(s => s.SaleDate >= fromDate && s.SaleDate < toDate)
            .ToListAsync();

        if (!sales.Any()) return;

        if (restoreStock)
        {
            foreach (var sale in sales)
            {
                if (sale.Status != SaleStatus.Cancelled)
                {
                    foreach (var item in sale.SaleItems)
                    {
                        if (item.IsOutsourced || !item.ProductId.HasValue) continue;

                        var product = await _productRepo.GetByIdIncludingInactiveAsync(item.ProductId.Value);
                        if (product != null)
                        {
                            product.CurrentStock += item.Quantity;
                            await _productRepo.UpdateAsync(product);
                        }

                        if (item.ProductVariantId.HasValue && item.ProductVariantId.Value > 0)
                        {
                            var variant = await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == item.ProductVariantId.Value);
                            if (variant != null)
                            {
                                variant.CurrentStock += item.Quantity;
                            }
                        }
                    }
                }
            }
            await _context.SaveChangesAsync();
        }

        _context.Sales.RemoveRange(sales);
        await _context.SaveChangesAsync();
    }

    public async Task<bool> DeleteSaleRecordAsync(int saleId)
    {
        var sale = await _context.Sales
            .Include(s => s.SaleItems)
            .FirstOrDefaultAsync(s => s.Id == saleId);

        if (sale == null) return false;

        // Ensure only Cancelled sales can be deleted from history
        if (sale.Status != SaleStatus.Cancelled)
        {
            throw new InvalidOperationException("Only Cancelled sales can be deleted from history.");
        }

        var saleItemIds = sale.SaleItems.Select(si => si.Id).ToList();
        if (saleItemIds.Any())
        {
            var relatedExchanges = await _context.Exchanges
                .Where(e => saleItemIds.Contains(e.OriginalSaleItemId))
                .ToListAsync();

            if (relatedExchanges.Any())
            {
                _context.Exchanges.RemoveRange(relatedExchanges);
            }
        }

        _context.Sales.Remove(sale);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeletePendingBillRecordAsync(int saleId)
    {
        return await DismissPendingBillFromHistoryAsync(saleId);
    }

    public async Task<bool> DismissPendingBillFromHistoryAsync(int saleId)
    {
        var sale = await _context.Sales
            .FirstOrDefaultAsync(s => s.Id == saleId);

        if (sale == null) return false;

        decimal remaining = Math.Max(0, sale.TotalAmount - sale.PaidAmount);
        if (remaining > 0)
        {
            throw new InvalidOperationException($"Cannot remove pending bill #{sale.InvoiceNumber} because it has an outstanding remaining balance of PKR {remaining:N0}. Only fully settled bills can be removed from pending history.");
        }

        sale.IsDismissedFromPendingHistory = true;
        var tag = $"[Cleared from Pending History on {DateTime.Now:yyyy-MM-dd HH:mm}]";
        sale.Notes = string.IsNullOrWhiteSpace(sale.Notes) ? tag : $"{sale.Notes} {tag}".Trim();

        await _saleRepo.UpdateAsync(sale);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<(int EligibleCount, int PreservedPendingCount, decimal EligibleRevenue)> GetCleanupPreviewAsync(DateTime cutoffDate)
    {
        var salesBeforeCutoff = await _context.Sales
            .AsNoTracking()
            .Where(s => s.SaleDate < cutoffDate)
            .ToListAsync();

        var preservedPending = salesBeforeCutoff
            .Where(s => s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned &&
                        (s.Status == SaleStatus.Pending || s.PaymentMethod == PaymentMethod.PayLater) &&
                        (s.TotalAmount - s.PaidAmount) > 0)
            .ToList();

        var eligible = salesBeforeCutoff
            .Where(s => !preservedPending.Contains(s))
            .ToList();

        decimal eligibleRevenue = eligible
            .Where(s => s.Status == SaleStatus.Completed)
            .Sum(s => s.TotalAmount);

        return (eligible.Count, preservedPending.Count, eligibleRevenue);
    }

    public async Task<(int DeletedCount, int PreservedPendingCount, string? BackupPath)> CleanupSalesHistoryAsync(DateTime cutoffDate, bool createBackup = true)
    {
        string? backupFilePath = null;

        if (createBackup)
        {
            try
            {
                var dbPath = AppPathHelper.GetDatabasePath();
                if (File.Exists(dbPath))
                {
                    var backupDir = AppPathHelper.GetManualBackupDirectory();
                    backupFilePath = Path.Combine(backupDir, $"POSBilling_PreCleanup_{DateTime.Now:yyyyMMdd_HHmmss}.db");
                    
                    // Checkpoint WAL to flush all active transactions into main DB before copy
                    try { await _context.Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(TRUNCATE);"); } catch { }
                    File.Copy(dbPath, backupFilePath, overwrite: true);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Automatic pre-cleanup database backup failed: {ex.Message}. Cleanup aborted to protect data.", ex);
            }
        }

        // Fetch sales before cutoff with child collections
        var salesBeforeCutoff = await _context.Sales
            .Include(s => s.SaleItems)
            .Include(s => s.Payments)
            .Where(s => s.SaleDate < cutoffDate)
            .ToListAsync();

        var preservedPending = salesBeforeCutoff
            .Where(s => s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned &&
                        (s.Status == SaleStatus.Pending || s.PaymentMethod == PaymentMethod.PayLater) &&
                        (s.TotalAmount - s.PaidAmount) > 0)
            .ToList();

        var eligibleSales = salesBeforeCutoff
            .Where(s => !preservedPending.Contains(s))
            .ToList();

        if (eligibleSales.Any())
        {
            var eligibleSaleIds = eligibleSales.Select(s => s.Id).ToList();
            var eligibleSaleItemIds = eligibleSales.SelectMany(s => s.SaleItems).Select(si => si.Id).ToList();

            // 1. Remove related exchanges
            if (eligibleSaleItemIds.Any())
            {
                var relatedExchanges = await _context.Exchanges
                    .Where(e => eligibleSaleItemIds.Contains(e.OriginalSaleItemId))
                    .ToListAsync();

                if (relatedExchanges.Any())
                {
                    _context.Exchanges.RemoveRange(relatedExchanges);
                }
            }

            // 2. Remove related payments
            var relatedPayments = await _context.Payments
                .Where(p => eligibleSaleIds.Contains(p.SaleId))
                .ToListAsync();
            if (relatedPayments.Any())
            {
                _context.Payments.RemoveRange(relatedPayments);
            }

            // 3. Remove sales (SaleItems cascade-deleted with Sale) - NOTE: Stock is intentionally preserved (not restocked)
            _context.Sales.RemoveRange(eligibleSales);
            await _context.SaveChangesAsync();

            // 4. Compact SQLite database to free up disk storage
            try
            {
                await _context.Database.ExecuteSqlRawAsync("VACUUM;");
            }
            catch { }
        }

        return (eligibleSales.Count, preservedPending.Count, backupFilePath);
    }

    public async Task<DashboardDto> GetDashboardDataAsync()
    {
        var today = DateTime.Today;
        var todayEnd = today.AddDays(1).AddTicks(-1);
        var monthStart = new DateTime(today.Year, today.Month, 1);

        var todaySales = await _saleRepo.GetTotalSalesAsync(today, todayEnd);
        var monthlySales = await _saleRepo.GetTotalSalesAsync(monthStart, todayEnd);
        var todayExpenses = (await _context.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDate >= today && e.ExpenseDate < today.AddDays(1))
            .Select(e => e.Amount)
            .ToListAsync()).Sum();
        var todayAdjustedExpenses = (await _context.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDate >= today && e.ExpenseDate < today.AddDays(1) && e.IsAdjusted)
            .Select(e => e.Amount)
            .ToListAsync()).Sum();
        var monthlyExpenses = (await _context.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDate >= monthStart && e.ExpenseDate < today.AddDays(1))
            .Select(e => e.Amount)
            .ToListAsync()).Sum();
        var monthlyAdjustedExpenses = (await _context.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDate >= monthStart && e.ExpenseDate < today.AddDays(1) && e.IsAdjusted)
            .Select(e => e.Amount)
            .ToListAsync()).Sum();

        var todayNetSales = todaySales - todayAdjustedExpenses;
        var monthlyNetSales = monthlySales - monthlyAdjustedExpenses;

        var totalProducts = await _context.Products.CountAsync(p => p.IsActive);
        var totalCustomers = await _context.Customers.CountAsync(c => c.IsActive);
        var totalSuppliers = await _context.Suppliers.CountAsync(s => s.IsActive);

        var allActiveProducts = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.ProductVariants)
            .Where(p => p.IsActive)
            .ToListAsync();

        var stockAlerts = new List<StockAlertDto>();
        var lowStockLegacyList = new List<ProductDto>();

        foreach (var p in allActiveProducts)
        {
            var activeVariants = p.ProductVariants.Where(v => v.IsActive).ToList();
            if (activeVariants.Count > 0)
            {
                // Product-level low stock check for products with variants (if overall total stock is low)
                if (p.CurrentStock <= p.MinimumStock)
                {
                    lowStockLegacyList.Add(ProductMapper.ToDto(p));
                }

                // 1. Check if ALL variants across the entire product are out of stock
                bool allVariantsOutOfStock = activeVariants.All(v => v.CurrentStock <= 0);
                if (allVariantsOutOfStock)
                {
                    stockAlerts.Add(new StockAlertDto(
                        p.Id,
                        p.Name,
                        p.Category?.Name ?? "—",
                        "All Colors & Sizes (Entire Product)",
                        0,
                        "✖ OUT OF STOCK (All Variants)",
                        "Critical",
                        p.MinimumStock
                    ));
                    continue;
                }

                // 2. Check Color Groupings (e.g. All Red Sizes Out of Stock)
                var colorGroups = activeVariants.GroupBy(v => string.IsNullOrWhiteSpace(v.Color) ? "Standard" : v.Color.Trim());
                foreach (var cg in colorGroups)
                {
                    var variantsInColor = cg.ToList();
                    var colorName = cg.Key;

                    // If multiple sizes exist for this color and ALL are out of stock:
                    if (variantsInColor.Count > 1 && variantsInColor.All(v => v.CurrentStock <= 0))
                    {
                        var sizesList = string.Join(", ", variantsInColor.Select(v => string.IsNullOrWhiteSpace(v.Size) ? "Std" : v.Size));
                        stockAlerts.Add(new StockAlertDto(
                            p.Id,
                            p.Name,
                            p.Category?.Name ?? "—",
                            $"Color: {colorName} (All Sizes: {sizesList})",
                            0,
                            $"⚠️ ALL '{colorName}' SIZES OUT OF STOCK",
                            "Critical",
                            0
                        ));
                    }
                    else
                    {
                        // Check individual color/size combinations
                        foreach (var v in variantsInColor)
                        {
                            var vColor = string.IsNullOrWhiteSpace(v.Color) ? "" : v.Color;
                            var vSize = string.IsNullOrWhiteSpace(v.Size) ? "" : v.Size;
                            var vInfo = string.Join(" - ", new[] { vColor, vSize }.Where(s => !string.IsNullOrEmpty(s)));
                            if (string.IsNullOrEmpty(vInfo)) vInfo = "Standard";

                            if (v.CurrentStock <= 0)
                            {
                                stockAlerts.Add(new StockAlertDto(
                                    p.Id,
                                    p.Name,
                                    p.Category?.Name ?? "—",
                                    vInfo,
                                    0,
                                    "✖ OUT OF STOCK (0 units)",
                                    "Critical",
                                    v.MinimumStock
                                ));
                            }
                            else if (v.CurrentStock <= v.MinimumStock)
                            {
                                stockAlerts.Add(new StockAlertDto(
                                    p.Id,
                                    p.Name,
                                    p.Category?.Name ?? "—",
                                    vInfo,
                                    v.CurrentStock,
                                    $"⚠️ Low Stock ({v.CurrentStock} left)",
                                    "Warning",
                                    v.MinimumStock
                                ));
                            }
                        }
                    }
                }
            }
            else
            {
                // Simple product without variants
                if (p.CurrentStock <= p.MinimumStock)
                {
                    lowStockLegacyList.Add(ProductMapper.ToDto(p));
                }
            }
        }

        var pendingBillsCount = await _context.Sales
            .AsNoTracking()
            .CountAsync(s => s.Status != SaleStatus.Cancelled &&
                             s.Status != SaleStatus.Returned &&
                             (s.Status == SaleStatus.Pending || s.PaymentMethod == PaymentMethod.PayLater) &&
                             (s.TotalAmount - s.PaidAmount) > 0);
        var recent = await _saleRepo.GetByDateRangeAsync(today.AddDays(-30), todayEnd);

        var topSellingRaw = await _saleRepo.GetTopSellingProductsAsync(5);
        var topSelling = topSellingRaw.Select(t => new TopSellingProductDto(
            t.ProductId,
            t.ProductName,
            t.TotalQuantitySold,
            t.TotalRevenue
        )).ToList();

        var graphDataRaw = await _saleRepo.GetSalesGraphDataAsync(today.AddDays(-6), todayEnd);
        var graphData = graphDataRaw.Select(g => new SalesGraphDataDto(
            g.Date,
            g.Amount
        )).ToList();

        var allSuppliers = await _context.Suppliers.AsNoTracking().Where(s => s.IsActive && s.TotalPendingAmount > 0 && s.DueDate != null).ToListAsync();
        var supplierAlerts = allSuppliers
            .Select(SupplierDto.FromEntity)
            .Where(s => s.IsPaymentAlertTriggered)
            .OrderBy(s => s.DueDate)
            .ToList();

        var todayPendingReceived = (await _context.Payments
            .AsNoTracking()
            .Include(p => p.Sale)
            .Where(p => p.PaidAt >= today && p.PaidAt <= todayEnd &&
                        p.Sale != null &&
                        p.Sale.Status != SaleStatus.Cancelled &&
                        p.Sale.Status != SaleStatus.Returned)
            .Select(p => p.Amount)
            .ToListAsync()).Sum();

        return new DashboardDto(
            todaySales, todayExpenses, todayNetSales,
            monthlySales, monthlyExpenses, monthlyNetSales,
            totalProducts, totalCustomers, totalSuppliers,
            lowStockLegacyList.Count,
            pendingBillsCount,
            recent.Take(10).Select(ToDto).ToList(),
            lowStockLegacyList,
            topSelling,
            graphData,
            supplierAlerts,
            stockAlerts,
            stockAlerts.Count,
            todayPendingReceived
        );
    }

    public async Task<decimal> GetTodayPendingAmountReceivedAsync()
    {
        var todayStart = DateTime.Today;
        var todayEnd = todayStart.AddDays(1).AddTicks(-1);
        return await GetPendingAmountReceivedByDateRangeAsync(todayStart, todayEnd);
    }

    public async Task<decimal> GetPendingAmountReceivedByDateRangeAsync(DateTime fromDate, DateTime toDate)
    {
        var received = (await _context.Payments
            .AsNoTracking()
            .Include(p => p.Sale)
            .Where(p => p.PaidAt >= fromDate && p.PaidAt <= toDate &&
                        p.Sale != null &&
                        p.Sale.Status != SaleStatus.Cancelled &&
                        p.Sale.Status != SaleStatus.Returned)
            .Select(p => p.Amount)
            .ToListAsync()).Sum();
        return received;
    }

    public async Task<IEnumerable<SaleDto>> GetPendingSalesAsync()
    {
        var pendingSales = await _context.Sales
            .AsNoTracking()
            .Include(s => s.SaleItems).ThenInclude(si => si.Product)
            .Include(s => s.Customer)
            .Include(s => s.Salesman)
            .Where(s => s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned &&
                        (s.Status == SaleStatus.Pending || s.PaymentMethod == PaymentMethod.PayLater) &&
                        (s.TotalAmount - s.PaidAmount) > 0)
            .OrderByDescending(s => s.SaleDate)
            .ToListAsync();

        return pendingSales.Select(ToDto);
    }

    public async Task<IEnumerable<PendingBillHistoryDto>> GetPendingSalesHistoryAsync()
    {
        var sales = await _context.Sales
            .AsNoTracking()
            .Include(s => s.SaleItems).ThenInclude(si => si.Product)
            .Include(s => s.Customer)
            .Include(s => s.Salesman)
            .Include(s => s.Payments)
            .Where(s => !s.IsDismissedFromPendingHistory && 
                        s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned &&
                       (s.PaymentMethod == PaymentMethod.PayLater || 
                        s.Status == SaleStatus.Pending || 
                        (s.Payments.Any() && s.PaymentMethod != PaymentMethod.Split) || 
                        (s.Notes != null && (s.Notes.Contains("Settled") || s.Notes.Contains("Partial Payment")))))
            .OrderByDescending(s => s.SaleDate)
            .ToListAsync();

        return sales.Select(s => new PendingBillHistoryDto(
            SaleId: s.Id,
            InvoiceNumber: s.InvoiceNumber,
            CustomerName: s.Customer?.Name ?? "Walk-in Customer",
            CustomerPhone: s.Customer?.Phone ?? "-",
            SalesmanName: s.Salesman?.Name ?? "None",
            SaleDate: s.SaleDate,
            TotalBill: s.TotalAmount,
            PaidAmount: s.PaidAmount,
            PendingAmount: Math.Max(0, s.TotalAmount - s.PaidAmount),
            PaymentMethod: s.PaymentMethod,
            Status: s.Status,
            Notes: s.Notes,
            Payments: s.Payments.OrderBy(p => p.PaidAt).Select(p => new PaymentDto(
                p.Id,
                p.SaleId,
                p.Method,
                p.Amount,
                p.PaidAt,
                p.Reference
            )).ToList()
        )).ToList();
    }

    public async Task<bool> SettlePendingSaleAsync(int saleId, PaymentMethod paymentMethod, decimal settleAmount)
    {
        if (settleAmount <= 0) throw new InvalidOperationException("Payment amount must be greater than zero.");

        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var sale = await _context.Sales
                .Include(s => s.SaleItems)
                .Include(s => s.Customer)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.Id == saleId);

            if (sale == null) return false;
            if (sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.Returned)
                throw new InvalidOperationException($"Cannot settle an invoice with status '{sale.Status}'.");

            decimal outstanding = Math.Max(0, sale.TotalAmount - sale.PaidAmount);
            if (outstanding <= 0 && sale.Status == SaleStatus.Completed) return false;

            if (settleAmount > outstanding)
            {
                throw new InvalidOperationException($"Payment amount (PKR {settleAmount:N0}) cannot exceed the remaining pending balance of PKR {outstanding:N0}.");
            }

            // If this sale already had an upfront paid amount recorded without a Payment row,
            // backfill it first so adding a settlement Payment row never drops the initial cash from Reports/Ledger!
            if (sale.PaidAmount > 0 && (sale.Payments == null || !sale.Payments.Any()))
            {
                decimal priorPaid = Math.Min(sale.PaidAmount, sale.TotalAmount);
                var priorMethod = (sale.PaymentMethod == PaymentMethod.Card) ? PaymentMethod.Card : PaymentMethod.Cash;
                _context.Payments.Add(new Payment
                {
                    SaleId = sale.Id,
                    Method = priorMethod,
                    Amount = priorPaid,
                    PaidAt = sale.SaleDate,
                    Reference = $"Initial payment for Inv #{sale.InvoiceNumber}"
                });
            }

            decimal newPaidAmount = sale.PaidAmount + settleAmount;

            // Record payment history entry
            _context.Payments.Add(new Payment
            {
                SaleId = sale.Id,
                Method = paymentMethod,
                Amount = settleAmount,
                PaidAt = DateTime.Now,
                Reference = $"Settlement payment for Inv #{sale.InvoiceNumber}"
            });

            if (newPaidAmount >= sale.TotalAmount)
            {
                sale.Status = SaleStatus.Completed;
                sale.PaymentMethod = paymentMethod;
                sale.PaidAmount = newPaidAmount;
                sale.ChangeAmount = Math.Max(0, newPaidAmount - sale.TotalAmount);

                var noteTag = $"[Settled PKR {settleAmount:N0} via {paymentMethod} on {DateTime.Now:yyyy-MM-dd HH:mm} - Fully Cleared]";
                sale.Notes = string.IsNullOrWhiteSpace(sale.Notes) ? noteTag : $"{sale.Notes} {noteTag}".Trim();
            }
            else
            {
                sale.PaidAmount = newPaidAmount;
                sale.Status = SaleStatus.Pending;
                sale.ChangeAmount = 0;

                decimal remaining = sale.TotalAmount - newPaidAmount;
                var noteTag = $"[Partial Payment PKR {settleAmount:N0} via {paymentMethod} on {DateTime.Now:yyyy-MM-dd HH:mm} | Remaining Pending: PKR {remaining:N0}]";
                sale.Notes = string.IsNullOrWhiteSpace(sale.Notes) ? noteTag : $"{sale.Notes} {noteTag}".Trim();
            }

            await _saleRepo.UpdateAsync(sale);
            await _context.SaveChangesAsync();

            if (transaction != null)
            {
                await transaction.CommitAsync();
            }

            _context.ChangeTracker.Clear();
            return true;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync();
            }
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<IEnumerable<OutsourceBillDto>> GetOutsourceBillsAsync(bool? pendingCostOnly = null)
    {
        var query = _context.Sales
            .AsNoTracking()
            .Include(s => s.Customer)
            .Include(s => s.Salesman)
            .Include(s => s.SaleItems)
                .ThenInclude(si => si.Product)
            .Where(s => s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned &&
                        (s.IsOutsourced || s.SaleItems.Any(si => si.IsOutsourced)));

        if (pendingCostOnly.HasValue)
        {
            if (pendingCostOnly.Value)
            {
                query = query.Where(s => s.HasPendingOutsourceCost);
            }
            else
            {
                query = query.Where(s => !s.HasPendingOutsourceCost);
            }
        }

        var sales = await query.OrderByDescending(s => s.SaleDate).ToListAsync();

        var result = new List<OutsourceBillDto>();
        foreach (var s in sales)
        {
            var outsourceItems = s.SaleItems.Where(si => si.IsOutsourced).Select(si =>
            {
                decimal itemCost = si.TotalCost > 0 ? si.TotalCost : (si.UnitCost * si.Quantity);
                decimal itemProfit = si.TotalPrice - itemCost;
                decimal itemMargin = si.TotalPrice > 0 ? ((itemProfit / si.TotalPrice) * 100m) : 0m;
                return new OutsourceItemDto(
                    si.Id,
                    si.OutsourceItemName ?? si.Product?.Name ?? "Outsourced Item",
                    si.Quantity,
                    si.UnitPrice,
                    si.TotalPrice,
                    si.UnitCost,
                    itemCost,
                    itemProfit,
                    Math.Round(itemMargin, 1),
                    si.OutsourceSupplier,
                    si.IsCostSettled
                );
            }).ToList();

            decimal totalCost = s.SaleItems.Sum(si => si.TotalCost > 0 ? si.TotalCost : (si.UnitCost * si.Quantity));
            decimal totalRevenue = s.TotalAmount;
            decimal totalProfit = totalRevenue - totalCost;
            decimal marginPercent = totalRevenue > 0 ? Math.Round((totalProfit / totalRevenue) * 100m, 1) : 0m;

            result.Add(new OutsourceBillDto(
                s.Id,
                s.InvoiceNumber,
                s.SaleDate,
                s.Customer?.Name ?? "Walk-in Customer",
                s.Customer?.Phone,
                s.Salesman?.Name,
                totalRevenue,
                totalCost,
                totalProfit,
                marginPercent,
                s.HasPendingOutsourceCost,
                s.PaymentMethod,
                s.Status,
                outsourceItems
            ));
        }

        return result;
    }

    public async Task<bool> SettleOutsourceCostAsync(int saleId, int saleItemId, decimal unitCost, string? supplierName)
    {
        var sale = await _context.Sales
            .Include(s => s.SaleItems)
            .FirstOrDefaultAsync(s => s.Id == saleId);

        if (sale == null) return false;

        var item = sale.SaleItems.FirstOrDefault(si => si.Id == saleItemId);
        if (item == null) return false;

        item.UnitCost = Math.Round(unitCost, 2);
        item.TotalCost = Math.Round(unitCost * item.Quantity, 2);
        if (!string.IsNullOrWhiteSpace(supplierName))
        {
            item.OutsourceSupplier = supplierName.Trim();
        }
        item.IsCostSettled = true;

        // Re-evaluate pending outsource status on parent sale
        sale.HasPendingOutsourceCost = sale.SaleItems.Any(si => si.IsOutsourced && !si.IsCostSettled);

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SettleAllOutsourceCostsForSaleAsync(int saleId, IList<SettleOutsourceItemDto> items)
    {
        var sale = await _context.Sales
            .Include(s => s.SaleItems)
            .FirstOrDefaultAsync(s => s.Id == saleId);

        if (sale == null) return false;

        foreach (var settleItem in items)
        {
            var item = sale.SaleItems.FirstOrDefault(si => si.Id == settleItem.SaleItemId);
            if (item != null)
            {
                item.UnitCost = Math.Round(settleItem.UnitCost, 2);
                item.TotalCost = Math.Round(settleItem.UnitCost * item.Quantity, 2);
                if (!string.IsNullOrWhiteSpace(settleItem.SupplierName))
                {
                    item.OutsourceSupplier = settleItem.SupplierName.Trim();
                }
                item.IsCostSettled = true;
            }
        }

        // Re-evaluate pending outsource status on parent sale
        sale.HasPendingOutsourceCost = sale.SaleItems.Any(si => si.IsOutsourced && !si.IsCostSettled);

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<SaleDto> UpdateSaleAsync(UpdateSaleDto dto)
    {
        if (dto.Items == null || !dto.Items.Any())
            throw new InvalidOperationException("Sale must contain at least one item.");
        if (dto.DiscountAmount < 0)
            throw new InvalidOperationException("Discount amount cannot be negative.");
        if (dto.ReturnAmount < 0)
            throw new InvalidOperationException("Return amount cannot be negative.");
        if (dto.PreviousPendingAmount < 0)
            throw new InvalidOperationException("Previous pending amount cannot be negative.");
        if (dto.TaxPercent < 0)
            throw new InvalidOperationException("Tax percent cannot be negative.");
        if (dto.PaidAmount < 0)
            throw new InvalidOperationException("Paid amount cannot be negative.");

        foreach (var item in dto.Items)
        {
            if (item.Quantity <= 0)
                throw new InvalidOperationException("Item quantity must be greater than zero.");
            if (item.UnitPrice < 0)
                throw new InvalidOperationException("Item unit price cannot be negative.");
            if (item.DiscountPercent < 0 || item.DiscountPercent > 100)
                throw new InvalidOperationException("Item discount percent must be between 0 and 100.");
        }

        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var sale = await _context.Sales
                .Include(s => s.SaleItems).ThenInclude(si => si.Product)
                .Include(s => s.SaleItems).ThenInclude(si => si.ProductVariant)
                .Include(s => s.Customer)
                .Include(s => s.Salesman)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.Id == dto.SaleId)
                ?? throw new KeyNotFoundException($"Sale #{dto.SaleId} not found.");

            if (sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.Returned)
            {
                throw new InvalidOperationException($"Cannot edit an invoice with status '{sale.Status}'.");
            }

            // Update customer details if provided (never overwrite another customer's record when switching phone/customer)
            if (!string.IsNullOrWhiteSpace(dto.CustomerName) || !string.IsNullOrWhiteSpace(dto.CustomerPhone))
            {
                var phone = dto.CustomerPhone?.Trim() ?? string.Empty;
                var name = string.IsNullOrWhiteSpace(dto.CustomerName) ? "Walk-in Customer" : dto.CustomerName.Trim();

                Customer? existing = null;
                if (!string.IsNullOrEmpty(phone))
                {
                    existing = await _context.Customers.FirstOrDefaultAsync(c => c.Phone == phone);
                }

                if (existing != null)
                {
                    if ((existing.Name == "Walk-in Customer" || string.IsNullOrWhiteSpace(existing.Name)) && name != "Walk-in Customer")
                    {
                        existing.Name = name;
                    }
                    if (!existing.IsActive) existing.IsActive = true;
                    sale.CustomerId = existing.Id;
                    sale.Customer = existing;
                }
                else if (sale.Customer != null)
                {
                    bool phoneChanged = !string.IsNullOrEmpty(phone) &&
                                        !string.IsNullOrEmpty(sale.Customer.Phone) &&
                                        !string.Equals(sale.Customer.Phone.Trim(), phone, StringComparison.OrdinalIgnoreCase);

                    if (phoneChanged)
                    {
                        // Switching to a brand-new phone number -> create a separate Customer so the old customer's history stays intact
                        var newCustomer = new Customer
                        {
                            Name = name,
                            Phone = phone,
                            IsActive = true,
                            CreatedAt = DateTime.Now
                        };
                        _context.Customers.Add(newCustomer);
                        await _context.SaveChangesAsync();
                        sale.CustomerId = newCustomer.Id;
                        sale.Customer = newCustomer;
                    }
                    else
                    {
                        sale.Customer.Name = name;
                        if (!string.IsNullOrEmpty(phone)) sale.Customer.Phone = phone;
                    }
                }
                else
                {
                    var newCustomer = new Customer
                    {
                        Name = name,
                        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone,
                        IsActive = true,
                        CreatedAt = DateTime.Now
                    };
                    _context.Customers.Add(newCustomer);
                    await _context.SaveChangesAsync();
                    sale.CustomerId = newCustomer.Id;
                    sale.Customer = newCustomer;
                }
            }

            sale.SalesmanId = dto.SalesmanId;
            if (dto.SalesmanId.HasValue && dto.SalesmanId.Value > 0)
            {
                sale.Salesman = await _context.Salesmen.FirstOrDefaultAsync(sm => sm.Id == dto.SalesmanId.Value);
            }
            else
            {
                sale.Salesman = null;
            }
            sale.PaymentMethod = dto.PaymentMethod;
            sale.OrderType = dto.OrderType;

            // 1. Handle Removed Items (restore stock FIRST so swapped/added items see full stock)
            var dtoExistingIds = dto.Items.Where(i => i.Id > 0).Select(i => i.Id).ToHashSet();
            var removedItems = sale.SaleItems.Where(si => !dtoExistingIds.Contains(si.Id)).ToList();

            foreach (var removed in removedItems)
            {
                if (!removed.IsOutsourced && removed.ProductId.HasValue && removed.ProductId.Value > 0)
                {
                    var product = await _productRepo.GetByIdIncludingInactiveAsync(removed.ProductId.Value);
                    if (product != null)
                    {
                        int stockBefore = product.CurrentStock;
                        var activeVariants = product.ProductVariants?.Where(v => v.IsActive).ToList()
                            ?? await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();

                        if (removed.ProductVariantId.HasValue && removed.ProductVariantId.Value > 0)
                        {
                            var variant = activeVariants.FirstOrDefault(v => v.Id == removed.ProductVariantId.Value)
                                ?? await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == removed.ProductVariantId.Value);
                            if (variant != null)
                            {
                                if (!variant.IsActive)
                                {
                                    variant.IsActive = true;
                                    if (!activeVariants.Contains(variant)) activeVariants.Add(variant);
                                }
                                variant.CurrentStock += removed.Quantity;
                            }
                        }

                        if (!product.IsActive) product.IsActive = true;
                        if (activeVariants.Count > 0)
                        {
                            product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
                        }
                        else
                        {
                            product.CurrentStock += removed.Quantity;
                        }

                        _context.Inventories.Add(new Inventory
                        {
                            ProductId = product.Id,
                            MovementType = StockMovementType.StockIn,
                            Quantity = removed.Quantity,
                            StockBefore = stockBefore,
                            StockAfter = product.CurrentStock,
                            Reference = $"RECEIPT EDIT - REMOVED ({sale.InvoiceNumber})",
                            UserId = (sale.UserId.HasValue && sale.UserId.Value > 0) ? sale.UserId.Value : null,
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                sale.SaleItems.Remove(removed);
                _context.SaleItems.Remove(removed);
            }

            decimal subTotal = 0m;

            // 2. Handle Modified Existing Items
            // Process quantity decreases BEFORE increases so returning stock on one line frees stock for another line
            var modifiedExistingPairs = dto.Items
                .Where(i => i.Id > 0)
                .Select(i => new { Dto = i, Existing = sale.SaleItems.FirstOrDefault(si => si.Id == i.Id) })
                .Where(x => x.Existing != null)
                .OrderBy(x => x.Dto.Quantity - x.Existing!.Quantity)
                .ToList();

            foreach (var pair in modifiedExistingPairs)
            {
                var itemDto = pair.Dto;
                var existingItem = pair.Existing!;

                int diff = itemDto.Quantity - existingItem.Quantity;
                Product? trackedProduct = null;
                ProductVariant? trackedVariant = null;

                if (!existingItem.IsOutsourced && existingItem.ProductId.HasValue && existingItem.ProductId.Value > 0)
                {
                    trackedProduct = await _productRepo.GetByIdIncludingInactiveAsync(existingItem.ProductId.Value);
                    if (trackedProduct != null)
                    {
                        var activeVariants = trackedProduct.ProductVariants?.Where(v => v.IsActive).ToList()
                            ?? await _context.ProductVariants.Where(v => v.ProductId == trackedProduct.Id && v.IsActive).ToListAsync();
                        if (activeVariants.Count > 0)
                        {
                            trackedProduct.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
                        }

                        if (existingItem.ProductVariantId.HasValue && existingItem.ProductVariantId.Value > 0)
                        {
                            trackedVariant = activeVariants.FirstOrDefault(v => v.Id == existingItem.ProductVariantId.Value)
                                ?? await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == existingItem.ProductVariantId.Value);
                        }

                        // Enforce Purchase Price floor
                        decimal purchaseFloor = trackedVariant?.PurchasePrice is > 0
                            ? trackedVariant.PurchasePrice.Value
                            : trackedProduct.PurchasePrice;
                        if (purchaseFloor > 0 && itemDto.UnitPrice < purchaseFloor)
                        {
                            throw new InvalidOperationException($"Unit price ({itemDto.UnitPrice}) for '{trackedProduct.Name}' cannot be less than purchase price ({purchaseFloor}).");
                        }

                        // Enforce Stock Concurrency & Availability
                        if (diff > 0)
                        {
                            if (trackedVariant != null)
                            {
                                if (trackedVariant.CurrentStock < diff)
                                {
                                    string vLabel = $"{trackedVariant.Color} {trackedVariant.Size}".Trim();
                                    throw new InvalidOperationException($"Insufficient stock for variant '{vLabel}' of '{trackedProduct.Name}'. Available in stock: {trackedVariant.CurrentStock}, requested additional: {diff}.");
                                }
                            }
                            else
                            {
                                if (trackedProduct.CurrentStock < diff)
                                {
                                    throw new InvalidOperationException($"Insufficient stock for '{trackedProduct.Name}'. Available in stock: {trackedProduct.CurrentStock}, requested additional: {diff}.");
                                }
                            }
                        }

                        if (diff != 0)
                        {
                            int stockBefore = trackedProduct.CurrentStock;
                            if (trackedVariant != null)
                            {
                                if (!trackedVariant.IsActive)
                                {
                                    trackedVariant.IsActive = true;
                                    if (!activeVariants.Contains(trackedVariant)) activeVariants.Add(trackedVariant);
                                }
                                trackedVariant.CurrentStock -= diff;
                            }

                            if (!trackedProduct.IsActive) trackedProduct.IsActive = true;
                            if (activeVariants.Count > 0)
                            {
                                trackedProduct.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
                            }
                            else
                            {
                                trackedProduct.CurrentStock -= diff; // if diff > 0, deducts; if diff < 0, restores
                            }

                            _context.Inventories.Add(new Inventory
                            {
                                ProductId = trackedProduct.Id,
                                MovementType = diff > 0 ? StockMovementType.StockOut : StockMovementType.StockIn,
                                Quantity = Math.Abs(diff),
                                StockBefore = stockBefore,
                                StockAfter = trackedProduct.CurrentStock,
                                Reference = diff > 0 ? $"RECEIPT EDIT - QTY INCREASE ({sale.InvoiceNumber})" : $"RECEIPT EDIT - QTY DECREASE ({sale.InvoiceNumber})",
                                UserId = (sale.UserId.HasValue && sale.UserId.Value > 0) ? sale.UserId.Value : null,
                                CreatedAt = DateTime.Now
                            });
                        }
                    }
                }

                existingItem.Quantity = itemDto.Quantity;
                existingItem.UnitPrice = itemDto.UnitPrice;
                existingItem.DiscountPercent = itemDto.DiscountPercent;
                existingItem.TotalPrice = Math.Round(itemDto.Quantity * itemDto.UnitPrice * (1 - itemDto.DiscountPercent / 100), 2);

                if (existingItem.IsOutsourced)
                {
                    if (itemDto.UnitCost > 0)
                    {
                        existingItem.UnitCost = Math.Round(itemDto.UnitCost, 2);
                        existingItem.IsCostSettled = true;
                    }
                    // Always recompute TotalCost for the updated quantity
                    existingItem.TotalCost = Math.Round(existingItem.UnitCost * existingItem.Quantity, 2);
                    if (!string.IsNullOrEmpty(itemDto.OutsourceSupplier))
                    {
                        existingItem.OutsourceSupplier = itemDto.OutsourceSupplier;
                    }
                }
                else if (trackedProduct != null)
                {
                    if (trackedVariant != null)
                    {
                        decimal vUnitCost = CostCalculator.CalculateVariantCost(
                            trackedProduct.PurchasePrice,
                            trackedProduct.Unit,
                            trackedVariant.Size ?? existingItem.SelectedSize,
                            trackedVariant.PurchasePrice);
                        existingItem.UnitCost = Math.Round(vUnitCost, 2);
                        existingItem.TotalCost = Math.Round(vUnitCost * existingItem.Quantity, 2);
                    }
                    else
                    {
                        existingItem.TotalCost = Math.Round(CostCalculator.CalculateHistoricalItemCost(existingItem, trackedProduct), 2);
                        existingItem.UnitCost = existingItem.Quantity > 0
                            ? Math.Round(existingItem.TotalCost / existingItem.Quantity, 2)
                            : trackedProduct.PurchasePrice;
                    }
                }

                if (!string.IsNullOrEmpty(itemDto.CustomPrices))
                {
                    existingItem.SelectedColor = $"PRICES:{itemDto.CustomPrices}";
                }

                subTotal += existingItem.TotalPrice;
            }

            // 3. Handle Newly Added Items (Id == 0)
            foreach (var itemDto in dto.Items.Where(i => i.Id == 0))
            {
                var lineTotal = Math.Round(itemDto.Quantity * itemDto.UnitPrice * (1 - itemDto.DiscountPercent / 100), 2);

                if (itemDto.IsOutsourced)
                {
                    var unitCost = itemDto.UnitCost > 0 ? Math.Round(itemDto.UnitCost, 2) : 0m;
                    var totalCost = Math.Round(unitCost * itemDto.Quantity, 2);

                    var newOutsourceItem = new SaleItem
                    {
                        SaleId = sale.Id,
                        ProductId = (itemDto.ProductId.HasValue && itemDto.ProductId.Value > 0) ? itemDto.ProductId.Value : null,
                        IsOutsourced = true,
                        OutsourceItemName = itemDto.OutsourceItemName ?? itemDto.ProductName ?? "Outsourced Item",
                        OutsourceSupplier = itemDto.OutsourceSupplier,
                        UnitCost = unitCost,
                        TotalCost = totalCost,
                        IsCostSettled = unitCost > 0,
                        Quantity = itemDto.Quantity,
                        UnitPrice = itemDto.UnitPrice,
                        DiscountPercent = itemDto.DiscountPercent,
                        TotalPrice = lineTotal,
                        SelectedSize = itemDto.SelectedSize,
                        SelectedColor = itemDto.SelectedColor
                    };
                    sale.SaleItems.Add(newOutsourceItem);
                    _context.SaleItems.Add(newOutsourceItem);
                    subTotal += lineTotal;
                }
                else if (itemDto.ProductId.HasValue && itemDto.ProductId.Value > 0)
                {
                    var product = await _productRepo.GetByIdIncludingInactiveAsync(itemDto.ProductId.Value)
                        ?? throw new KeyNotFoundException($"Product #{itemDto.ProductId.Value} not found.");

                    var activeVariants = product.ProductVariants?.Where(v => v.IsActive).ToList()
                        ?? await _context.ProductVariants.Where(v => v.ProductId == product.Id && v.IsActive).ToListAsync();
                    if (activeVariants.Count > 0)
                    {
                        product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
                    }

                    ProductVariant? variant = null;
                    int? variantId = (itemDto.ProductVariantId.HasValue && itemDto.ProductVariantId.Value > 0) ? itemDto.ProductVariantId.Value : null;
                    if (variantId.HasValue)
                    {
                        variant = activeVariants.FirstOrDefault(v => v.Id == variantId.Value)
                            ?? await _context.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId.Value);
                    }

                    // Enforce Purchase Price floor
                    decimal purchaseFloor = variant?.PurchasePrice is > 0
                        ? variant.PurchasePrice.Value
                        : product.PurchasePrice;
                    if (purchaseFloor > 0 && itemDto.UnitPrice < purchaseFloor)
                    {
                        throw new InvalidOperationException($"Unit price ({itemDto.UnitPrice}) for '{product.Name}' cannot be less than purchase price ({purchaseFloor}).");
                    }

                    // Enforce Stock Concurrency & Availability
                    if (variant != null)
                    {
                        if (variant.CurrentStock < itemDto.Quantity)
                        {
                            string vLabel = $"{variant.Color} {variant.Size}".Trim();
                            throw new InvalidOperationException($"Insufficient stock for variant '{vLabel}' of '{product.Name}'. Available in stock: {variant.CurrentStock}, requested: {itemDto.Quantity}.");
                        }
                    }
                    else
                    {
                        if (product.CurrentStock < itemDto.Quantity)
                        {
                            throw new InvalidOperationException($"Insufficient stock for '{product.Name}'. Available in stock: {product.CurrentStock}, requested: {itemDto.Quantity}.");
                        }
                    }

                    int stockBefore = product.CurrentStock;
                    if (variant != null)
                    {
                        if (!variant.IsActive)
                        {
                            variant.IsActive = true;
                            if (!activeVariants.Contains(variant)) activeVariants.Add(variant);
                        }
                        variant.CurrentStock -= itemDto.Quantity;
                    }

                    if (!product.IsActive) product.IsActive = true;
                    if (activeVariants.Count > 0)
                    {
                        product.CurrentStock = activeVariants.Sum(v => v.CurrentStock);
                    }
                    else
                    {
                        product.CurrentStock -= itemDto.Quantity;
                    }

                    _context.Inventories.Add(new Inventory
                    {
                        ProductId = product.Id,
                        MovementType = StockMovementType.StockOut,
                        Quantity = itemDto.Quantity,
                        StockBefore = stockBefore,
                        StockAfter = product.CurrentStock,
                        Reference = $"RECEIPT EDIT - ADDED ({sale.InvoiceNumber})",
                        UserId = (sale.UserId.HasValue && sale.UserId.Value > 0) ? sale.UserId.Value : null,
                        CreatedAt = DateTime.Now
                    });

                    decimal unitCost = variant != null
                        ? CostCalculator.CalculateVariantCost(product.PurchasePrice, product.Unit, variant.Size ?? itemDto.SelectedSize, variant.PurchasePrice)
                        : CostCalculator.CalculateCostFromSizeAndUnit(product.PurchasePrice, product.Unit, itemDto.SelectedSize);
                    decimal totalCost = Math.Round(unitCost * itemDto.Quantity, 2);

                    var newSaleItem = new SaleItem
                    {
                        SaleId = sale.Id,
                        ProductId = product.Id,
                        Product = product,
                        ProductVariantId = variantId,
                        SelectedSize = itemDto.SelectedSize,
                        SelectedColor = !string.IsNullOrEmpty(itemDto.CustomPrices) ? $"PRICES:{itemDto.CustomPrices}" : itemDto.SelectedColor,
                        Quantity = itemDto.Quantity,
                        UnitPrice = itemDto.UnitPrice,
                        UnitCost = Math.Round(unitCost, 2),
                        TotalCost = totalCost,
                        DiscountPercent = itemDto.DiscountPercent,
                        TotalPrice = lineTotal,
                        WarrantyDays = product.WarrantyDays,
                        WarrantyExpiresAt = product.WarrantyDays.HasValue && product.WarrantyDays.Value > 0
                            ? (DateTime?)DateTime.Now.AddDays(product.WarrantyDays.Value)
                            : null
                    };

                    sale.SaleItems.Add(newSaleItem);
                    _context.SaleItems.Add(newSaleItem);
                    subTotal += lineTotal;
                }
            }

            if (dto.DiscountAmount > subTotal)
            {
                throw new InvalidOperationException("Discount amount cannot be greater than subtotal.");
            }

            sale.SubTotal = subTotal;
            sale.DiscountAmount = dto.DiscountAmount;
            sale.ReturnAmount = dto.ReturnAmount;
            sale.PreviousPendingAmount = Math.Max(0, dto.PreviousPendingAmount);
            sale.TaxPercent = dto.TaxPercent;
            sale.TaxAmount = Math.Round(subTotal * (dto.TaxPercent / 100), 2);
            sale.TotalAmount = Math.Max(0, Math.Round(subTotal - dto.DiscountAmount - dto.ReturnAmount + sale.TaxAmount + sale.PreviousPendingAmount, 0, MidpointRounding.AwayFromZero));

            var paid = dto.PaidAmount;
            if (dto.PaymentMethod != PaymentMethod.PayLater && paid <= 0)
            {
                paid = sale.TotalAmount;
            }

            sale.PaidAmount = Math.Max(0, paid);
            sale.ChangeAmount = Math.Max(0, sale.PaidAmount - sale.TotalAmount);

            // Update status and pending tracking consistently
            if (dto.PaymentMethod == PaymentMethod.PayLater)
            {
                if (sale.PaidAmount >= sale.TotalAmount && sale.TotalAmount > 0)
                {
                    sale.Status = SaleStatus.Completed;
                }
                else
                {
                    sale.Status = SaleStatus.Pending;
                    sale.IsDismissedFromPendingHistory = false;
                }
            }
            else
            {
                // Cash, Card, Split, etc.
                if (sale.PaidAmount >= sale.TotalAmount)
                {
                    sale.Status = SaleStatus.Completed;
                }
                else
                {
                    sale.Status = SaleStatus.Pending;
                    sale.IsDismissedFromPendingHistory = false;
                }
            }

            // 4. Synchronize Payments table so SUM(Payments.Amount) ALWAYS matches effectivePaid
            // whenever the sale is Pending, PayLater, or already has Payment records.
            decimal effectivePaid = Math.Min(sale.PaidAmount, sale.TotalAmount);
            var existingPayments = sale.Payments.OrderBy(p => p.PaidAt).ToList();
            bool shouldTrackPayments = sale.Status == SaleStatus.Pending
                || sale.PaymentMethod == PaymentMethod.PayLater
                || existingPayments.Any();

            if (shouldTrackPayments)
            {
                var paymentChannel = (sale.PaymentMethod == PaymentMethod.Card) ? PaymentMethod.Card : PaymentMethod.Cash;

                if (effectivePaid <= 0)
                {
                    foreach (var ep in existingPayments)
                    {
                        sale.Payments.Remove(ep);
                        _context.Payments.Remove(ep);
                    }
                }
                else if (!existingPayments.Any())
                {
                    var initialPayment = new Payment
                    {
                        SaleId = sale.Id,
                        Method = paymentChannel,
                        Amount = effectivePaid,
                        PaidAt = sale.SaleDate,
                        Reference = $"Initial down payment for Inv #{sale.InvoiceNumber}"
                    };
                    sale.Payments.Add(initialPayment);
                    _context.Payments.Add(initialPayment);
                }
                else if (existingPayments.Count == 1)
                {
                    existingPayments[0].Amount = effectivePaid;
                    if (sale.PaymentMethod == PaymentMethod.Cash || sale.PaymentMethod == PaymentMethod.Card)
                    {
                        existingPayments[0].Method = sale.PaymentMethod;
                    }
                }
                else
                {
                    decimal paymentsSum = existingPayments.Sum(p => p.Amount);
                    if (effectivePaid > paymentsSum)
                    {
                        var adjPayment = new Payment
                        {
                            SaleId = sale.Id,
                            Method = paymentChannel,
                            Amount = effectivePaid - paymentsSum,
                            PaidAt = DateTime.Now,
                            Reference = $"Receipt edit payment adjustment for Inv #{sale.InvoiceNumber}"
                        };
                        sale.Payments.Add(adjPayment);
                        _context.Payments.Add(adjPayment);
                    }
                    else if (effectivePaid < paymentsSum)
                    {
                        decimal excess = paymentsSum - effectivePaid;
                        for (int idx = existingPayments.Count - 1; idx >= 0 && excess > 0; idx--)
                        {
                            var ep = existingPayments[idx];
                            if (ep.Amount <= excess)
                            {
                                excess -= ep.Amount;
                                sale.Payments.Remove(ep);
                                _context.Payments.Remove(ep);
                            }
                            else
                            {
                                ep.Amount -= excess;
                                excess = 0;
                            }
                        }
                    }
                }
            }

            // Re-evaluate pending outsource status and outsourced flag on parent sale
            sale.IsOutsourced = sale.SaleItems.Any(si => si.IsOutsourced);
            sale.HasPendingOutsourceCost = sale.SaleItems.Any(si => si.IsOutsourced && !si.IsCostSettled);

            // Mark as edited in notes
            var editTag = $"[Edited on {DateTime.Now:yyyy-MM-dd HH:mm}]";
            if (string.IsNullOrWhiteSpace(sale.Notes))
            {
                sale.Notes = editTag;
            }
            else if (!sale.Notes.Contains("[Edited"))
            {
                sale.Notes = $"{sale.Notes} {editTag}".Trim();
            }

            await _context.SaveChangesAsync();

            if (transaction != null)
            {
                await transaction.CommitAsync();
            }

            if (sale.SalesmanId.HasValue && sale.Salesman == null)
        {
            sale.Salesman = await _context.Salesmen
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == sale.SalesmanId.Value);
        }

        if (sale.CustomerId.HasValue && sale.Customer == null)
        {
            sale.Customer = await _context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == sale.CustomerId.Value);
        }

        var result = ToDto(sale);
            _context.ChangeTracker.Clear();
            return result;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync();
            }
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    private static SaleDto ToDto(Sale s) => new(
        s.Id, s.InvoiceNumber,
        s.CustomerId, s.Customer?.Name, s.Customer?.Phone,
        s.SalesmanId, s.Salesman?.Name,
        s.SaleDate, s.SubTotal,
        s.DiscountAmount, s.TaxPercent, s.TaxAmount,
        s.TotalAmount, s.PaidAmount, s.ChangeAmount,
        s.PaymentMethod, s.OrderType, s.Status, s.HasReceipt,
        (s.SaleItems ?? new List<SaleItem>()).Select(si =>
        {
            var pName = si.IsOutsourced
                ? (string.IsNullOrWhiteSpace(si.OutsourceItemName) ? "Arranged Item" : si.OutsourceItemName)
                : (string.IsNullOrWhiteSpace(si.Product?.Name) ? (si.ProductId > 0 ? $"Product #{si.ProductId}" : "Product") : si.Product.Name);
            
            string? colorInfo = si.SelectedColor;
            string? customPrices = null;
            if (!string.IsNullOrEmpty(colorInfo) && colorInfo.StartsWith("PRICES:"))
            {
                customPrices = colorInfo.Substring("PRICES:".Length);
                colorInfo = null;
            }

            var vDetails = string.Join(", ", new[] { colorInfo, si.SelectedSize }.Where(str => !string.IsNullOrWhiteSpace(str)));
            var fullDisplayName = (!string.IsNullOrWhiteSpace(vDetails) && !pName.Contains(vDetails, StringComparison.OrdinalIgnoreCase))
                ? $"{pName} ({vDetails})"
                : pName;

            return new SaleItemDto(
                si.Id,
                si.ProductId,
                fullDisplayName,
                si.Quantity, si.UnitPrice,
                si.DiscountPercent, si.TotalPrice,
                si.WarrantyDays, si.WarrantyExpiresAt,
                si.ProductVariantId,
                si.SelectedSize,
                colorInfo,
                customPrices,
                si.IsOutsourced,
                si.OutsourceItemName,
                si.OutsourceSupplier,
                si.IsCostSettled,
                si.UnitCost,
                si.TotalCost
            );
        }).ToList(),
        s.Notes,
        s.IsOutsourced,
        s.HasPendingOutsourceCost,
        s.ReturnAmount,
        s.PreviousPendingAmount,
        s.Payments?.OrderBy(p => p.PaidAt).Select(p => new PaymentDto(
            p.Id,
            p.SaleId,
            p.Method,
            p.Amount,
            p.PaidAt,
            p.Reference
        )).ToList()
    );
}
