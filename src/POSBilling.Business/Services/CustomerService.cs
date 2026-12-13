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

public class CustomerService : ICustomerService
{
    private readonly POSBillingDbContext _context;

    public CustomerService(POSBillingDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<CustomerDto>> GetAllAsync(bool includeInactive = false)
    {
        var query = _context.Customers
            .Include(c => c.Sales)
            .AsNoTracking();

        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        var customers = await query
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        return customers.Select(ToDto);
    }

    public async Task<CustomerDto?> GetByIdAsync(int id)
    {
        var customer = await _context.Customers
            .Include(c => c.Sales)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);

        return customer == null ? null : ToDto(customer);
    }

    public async Task<CustomerDto?> GetByPhoneAsync(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;

        var clean = phone.Trim();
        var customer = await _context.Customers
            .Include(c => c.Sales)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Phone == clean && c.IsActive);

        return customer == null ? null : ToDto(customer);
    }

    public async Task<CustomerDto> CreateAsync(CreateCustomerDto dto)
    {
        var cleanName = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanName))
        {
            throw new ArgumentException("Customer name is required.");
        }

        var cleanPhone = dto.Phone?.Trim();
        if (!string.IsNullOrWhiteSpace(cleanPhone))
        {
            var exists = await _context.Customers.AnyAsync(c => c.Phone == cleanPhone && c.IsActive);
            if (exists)
            {
                throw new InvalidOperationException($"A customer with phone number '{cleanPhone}' already exists.");
            }
        }

        var customer = new Customer
        {
            Name = cleanName,
            Phone = string.IsNullOrWhiteSpace(cleanPhone) ? null : cleanPhone,
            Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim(),
            Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim(),
            TotalPurchases = 0,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync();

        return ToDto(customer);
    }

    public async Task<CustomerDto> UpdateAsync(UpdateCustomerDto dto)
    {
        var customer = await _context.Customers
            .Include(c => c.Sales)
            .FirstOrDefaultAsync(c => c.Id == dto.Id)
            ?? throw new KeyNotFoundException($"Customer with ID {dto.Id} not found.");

        var cleanName = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanName))
        {
            throw new ArgumentException("Customer name is required.");
        }

        var cleanPhone = dto.Phone?.Trim();
        if (!string.IsNullOrWhiteSpace(cleanPhone))
        {
            var phoneConflict = await _context.Customers
                .AnyAsync(c => c.Phone == cleanPhone && c.Id != dto.Id && c.IsActive);
            if (phoneConflict)
            {
                throw new InvalidOperationException($"Another customer with phone number '{cleanPhone}' already exists.");
            }
        }

        customer.Name = cleanName;
        customer.Phone = string.IsNullOrWhiteSpace(cleanPhone) ? null : cleanPhone;
        customer.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
        customer.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
        customer.IsActive = dto.IsActive;

        await _context.SaveChangesAsync();

        return ToDto(customer);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var customer = await _context.Customers
            .Include(c => c.Sales)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (customer == null) return false;

        // If customer has sales history, soft-delete to maintain sales integrity
        if (customer.Sales.Any())
        {
            customer.IsActive = false;
        }
        else
        {
            _context.Customers.Remove(customer);
        }

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> PermanentDeleteAsync(int id)
    {
        var customer = await _context.Customers
            .Include(c => c.Sales)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (customer == null) return false;

        // Safely detach from sales history so invoices and financial reports remain intact
        if (customer.Sales != null && customer.Sales.Any())
        {
            foreach (var sale in customer.Sales)
            {
                sale.CustomerId = null;
            }
        }

        _context.Customers.Remove(customer);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ToggleStatusAsync(int id)
    {
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == id);
        if (customer == null) return false;

        customer.IsActive = !customer.IsActive;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<CustomerDto> FindOrCreateAsync(string name, string? phone, string? email = null, string? address = null, decimal purchaseAmount = 0)
    {
        var cleanName = string.IsNullOrWhiteSpace(name) ? "Walk-in Customer" : name.Trim();
        var cleanPhone = phone?.Trim();

        Customer? customer = null;

        if (!string.IsNullOrWhiteSpace(cleanPhone))
        {
            customer = await _context.Customers
                .Include(c => c.Sales)
                .FirstOrDefaultAsync(c => c.Phone == cleanPhone);
        }

        if (customer == null)
        {
            customer = new Customer
            {
                Name = cleanName,
                Phone = string.IsNullOrWhiteSpace(cleanPhone) ? null : cleanPhone,
                Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
                Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim(),
                TotalPurchases = Math.Max(0, purchaseAmount),
                IsActive = true,
                CreatedAt = DateTime.Now
            };
            _context.Customers.Add(customer);
        }
        else
        {
            // If existing customer had placeholder name and now provided a real name, update it
            if ((customer.Name == "Walk-in Customer" || string.IsNullOrWhiteSpace(customer.Name)) && cleanName != "Walk-in Customer")
            {
                customer.Name = cleanName;
            }
            if (string.IsNullOrWhiteSpace(customer.Email) && !string.IsNullOrWhiteSpace(email))
            {
                customer.Email = email.Trim();
            }
            if (string.IsNullOrWhiteSpace(customer.Address) && !string.IsNullOrWhiteSpace(address))
            {
                customer.Address = address.Trim();
            }
            if (!customer.IsActive)
            {
                customer.IsActive = true;
            }
            if (purchaseAmount > 0)
            {
                customer.TotalPurchases += purchaseAmount;
            }
        }

        await _context.SaveChangesAsync();
        return ToDto(customer);
    }

    public async Task<CustomerLedgerDto?> GetCustomerLedgerAsync(int customerId, DateTime? fromDate = null, DateTime? toDate = null)
    {
        var customer = await _context.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == customerId);

        if (customer == null) return null;

        var sales = await _context.Sales
            .AsNoTracking()
            .Include(s => s.SaleItems).ThenInclude(si => si.Product)
            .Include(s => s.Payments)
            .Where(s => s.CustomerId == customerId &&
                        s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned)
            .OrderBy(s => s.SaleDate)
            .ToListAsync();

        // Build flat chronological transaction list
        var rawEvents = new List<CustomerLedgerEntryDto>();

        foreach (var sale in sales)
        {
            var itemDetails = (sale.SaleItems ?? new List<SaleItem>()).Select(si =>
            {
                var pName = si.IsOutsourced
                    ? (string.IsNullOrWhiteSpace(si.OutsourceItemName) ? "Arranged Item" : si.OutsourceItemName)
                    : (string.IsNullOrWhiteSpace(si.Product?.Name) ? (si.ProductId > 0 ? $"Product #{si.ProductId}" : "Product") : si.Product.Name);

                string? colorInfo = si.SelectedColor;
                if (!string.IsNullOrEmpty(colorInfo) && colorInfo.StartsWith("PRICES:"))
                    colorInfo = null;

                var vDetails = string.Join(", ", new[] { colorInfo, si.SelectedSize }.Where(str => !string.IsNullOrWhiteSpace(str)));

                return new CustomerLedgerItemDetailDto(
                    pName,
                    si.Quantity,
                    si.UnitPrice,
                    si.DiscountPercent,
                    si.TotalPrice,
                    string.IsNullOrWhiteSpace(vDetails) ? null : vDetails
                );
            }).ToList();

            string invDesc = $"Sale Invoice ({sale.PaymentMethod})";
            if (sale.ReturnAmount > 0)
            {
                invDesc += $" [Includes Return Adj: PKR {sale.ReturnAmount:N0}]";
            }

            // 1. Invoice Debit Entry
            rawEvents.Add(new CustomerLedgerEntryDto(
                Date: sale.SaleDate,
                EntryType: LedgerEntryType.Invoice,
                Reference: sale.InvoiceNumber,
                Description: invDesc,
                Debit: sale.TotalAmount,
                Credit: 0m,
                RunningBalance: 0m,
                SaleId: sale.Id,
                PaymentId: null,
                PaymentMethod: sale.PaymentMethod,
                SaleStatus: sale.Status,
                Items: itemDetails
            ));

            // 2. Payment Credit Entries
            if (sale.Payments != null && sale.Payments.Any())
            {
                foreach (var p in sale.Payments)
                {
                    string payRef = $"PAY-INV-{sale.InvoiceNumber}";
                    string payDesc = string.IsNullOrWhiteSpace(p.Reference)
                        ? $"Payment Received ({p.Method})"
                        : p.Reference;

                    rawEvents.Add(new CustomerLedgerEntryDto(
                        Date: p.PaidAt,
                        EntryType: LedgerEntryType.Payment,
                        Reference: payRef,
                        Description: payDesc,
                        Debit: 0m,
                        Credit: p.Amount,
                        RunningBalance: 0m,
                        SaleId: sale.Id,
                        PaymentId: p.Id,
                        PaymentMethod: p.Method,
                        SaleStatus: sale.Status,
                        Items: null
                    ));
                }
            }
            else if (sale.PaidAmount > 0)
            {
                // Standalone paid amount without separate payment records (e.g. upfront Cash)
                // Cap at TotalAmount so customer change given back never creates fake excess credit
                decimal effectivePaid = Math.Min(sale.PaidAmount, sale.TotalAmount);
                rawEvents.Add(new CustomerLedgerEntryDto(
                    Date: sale.SaleDate,
                    EntryType: LedgerEntryType.Payment,
                    Reference: $"PAY-INV-{sale.InvoiceNumber}",
                    Description: $"Payment Received ({sale.PaymentMethod})",
                    Debit: 0m,
                    Credit: effectivePaid,
                    RunningBalance: 0m,
                    SaleId: sale.Id,
                    PaymentId: null,
                    PaymentMethod: sale.PaymentMethod,
                    SaleStatus: sale.Status,
                    Items: null
                ));
            }
        }

        // Sort all events chronologically
        var sortedEvents = rawEvents
            .OrderBy(e => e.Date)
            .ThenBy(e => e.EntryType == LedgerEntryType.Invoice ? 0 : 1)
            .ToList();

        decimal openingBalance = 0m;
        var filteredEvents = new List<CustomerLedgerEntryDto>();
        decimal currentRunningBalance = 0m;

        DateTime? startCutoff = fromDate?.Date;
        DateTime? endCutoff = toDate?.Date.AddDays(1).AddTicks(-1);

        foreach (var ev in sortedEvents)
        {
            if (startCutoff.HasValue && ev.Date < startCutoff.Value)
            {
                openingBalance += (ev.Debit - ev.Credit);
            }
            else if (!endCutoff.HasValue || ev.Date <= endCutoff.Value)
            {
                if (filteredEvents.Count == 0)
                {
                    currentRunningBalance = openingBalance;
                }

                currentRunningBalance += (ev.Debit - ev.Credit);

                var entryWithBalance = ev with { RunningBalance = currentRunningBalance };
                filteredEvents.Add(entryWithBalance);
            }
        }

        if (filteredEvents.Count == 0)
        {
            currentRunningBalance = openingBalance;
        }

        decimal totalDebit = filteredEvents.Sum(e => e.Debit);
        decimal totalCredit = filteredEvents.Sum(e => e.Credit);
        int invoiceCount = filteredEvents.Count(e => e.EntryType == LedgerEntryType.Invoice);
        int paymentCount = filteredEvents.Count(e => e.EntryType == LedgerEntryType.Payment);

        var summary = new CustomerLedgerSummaryDto(
            TotalDebit: totalDebit,
            TotalCredit: totalCredit,
            CurrentBalance: currentRunningBalance,
            TotalInvoicesCount: invoiceCount,
            TotalPaymentsCount: paymentCount,
            FirstTransactionDate: filteredEvents.FirstOrDefault()?.Date,
            LastTransactionDate: filteredEvents.LastOrDefault()?.Date
        );

        return new CustomerLedgerDto(
            CustomerId: customer.Id,
            CustomerName: customer.Name,
            CustomerPhone: customer.Phone,
            CustomerEmail: customer.Email,
            CustomerAddress: customer.Address,
            DateFrom: fromDate,
            DateTo: toDate,
            OpeningBalance: openingBalance,
            Summary: summary,
            Entries: filteredEvents
        );
    }

    private static CustomerDto ToDto(Customer c)
    {
        var validSales = c.Sales?
            .Where(s => s.Status != SaleStatus.Cancelled && s.Status != SaleStatus.Returned)
            .ToList() ?? new List<Sale>();

        int orderCount = validSales.Count;
        decimal totalSpent = validSales.Sum(s => s.TotalAmount);
        if (totalSpent == 0 && c.TotalPurchases > 0)
        {
            totalSpent = c.TotalPurchases;
        }

        DateTime? lastOrder = validSales.OrderByDescending(s => s.SaleDate)
            .Select(s => (DateTime?)s.SaleDate)
            .FirstOrDefault();

        return new CustomerDto(
            c.Id,
            c.Name,
            c.Phone,
            c.Email,
            c.Address,
            orderCount,
            totalSpent,
            lastOrder,
            c.IsActive,
            c.CreatedAt
        );
    }

    public async Task<List<CustomerReceivableSummaryDto>> GetCreditReceivablesSummaryAsync()
    {
        var customers = await _context.Customers
            .AsNoTracking()
            .Include(c => c.Sales)
                .ThenInclude(s => s.Payments)
            .ToListAsync();

        var result = new List<CustomerReceivableSummaryDto>();

        foreach (var c in customers)
        {
            var validSales = (c.Sales ?? new List<Sale>())
                .Where(s => s.Status != SaleStatus.Cancelled && s.Status != SaleStatus.Returned)
                .ToList();

            if (validSales.Count == 0) continue;

            decimal totalBilled = validSales.Sum(s => s.TotalAmount);
            decimal totalPaid = validSales.Sum(s =>
                (s.Payments != null && s.Payments.Count > 0)
                    ? s.Payments.Sum(p => p.Amount)
                    : s.PaidAmount);

            decimal due = totalBilled - totalPaid;
            if (due <= 0.01m) continue;

            int pendingCount = validSales.Count(s =>
            {
                decimal salePaid = (s.Payments != null && s.Payments.Count > 0)
                    ? s.Payments.Sum(p => p.Amount)
                    : s.PaidAmount;
                return s.TotalAmount - salePaid > 0.01m || s.Status == SaleStatus.Pending;
            });

            DateTime? lastSale = validSales.Max(s => (DateTime?)s.SaleDate);

            result.Add(new CustomerReceivableSummaryDto(
                CustomerId: c.Id,
                CustomerName: c.Name,
                Phone: c.Phone,
                PendingInvoicesCount: pendingCount,
                TotalCreditGiven: totalBilled,
                TotalPaid: totalPaid,
                OutstandingDue: due,
                LastSaleDate: lastSale
            ));
        }

        return result.OrderByDescending(r => r.OutstandingDue).ToList();
    }
}
