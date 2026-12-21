using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Data.Context;
using POSBilling.Data.Models;

namespace POSBilling.Data.Repositories;

public class SaleRepository : Repository<Sale>, ISaleRepository
{
    public SaleRepository(POSBillingDbContext context) : base(context) { }

    public async Task<Sale?> GetWithItemsAsync(int id)
        => await _dbSet.Include(s => s.SaleItems)
                       .ThenInclude(si => si.Product)
                       .Include(s => s.Salesman)
                       .FirstOrDefaultAsync(s => s.Id == id);

    public async Task<IEnumerable<Sale>> GetByDateRangeAsync(DateTime from, DateTime to)
        => await _dbSet.AsNoTracking()
                       .Include(s => s.SaleItems)
                       .ThenInclude(si => si.Product)
                       .Include(s => s.Salesman)
                       .Include(s => s.Customer)
                       .Include(s => s.Payments)
                       .Where(s => s.SaleDate >= from && s.SaleDate <= to)
                       .OrderByDescending(s => s.SaleDate)
                       .ToListAsync();

    public async Task<IEnumerable<Sale>> GetByCustomerAsync(int customerId)
        => await _dbSet.AsNoTracking()
                       .Include(s => s.Salesman)
                       .Where(s => s.CustomerId == customerId)
                       .OrderByDescending(s => s.SaleDate)
                       .ToListAsync();

    public async Task<Sale?> GetByInvoiceNumberAsync(string invoiceNumber)
        => await _dbSet.AsNoTracking()
                       .Include(s => s.SaleItems)
                        .ThenInclude(si => si.Product)
                       .Include(s => s.Salesman)
                       .Include(s => s.Customer)
                       .Include(s => s.Payments)
                       .FirstOrDefaultAsync(s => s.InvoiceNumber == invoiceNumber);

    public async Task<decimal> GetTotalSalesAsync(DateTime from, DateTime to)
    {
        var amounts = await _dbSet.AsNoTracking()
            .Where(s => s.SaleDate >= from && s.SaleDate <= to &&
                        s.Status != Common.Enums.SaleStatus.Cancelled &&
                        s.Status != Common.Enums.SaleStatus.Returned)
            .Select(s => s.TotalAmount)
            .ToListAsync();
        return amounts.Sum();
    }

    public async Task<IEnumerable<(int ProductId, string ProductName, int TotalQuantitySold, decimal TotalRevenue)>> GetTopSellingProductsAsync(int count)
    {
        var saleItems = await _context.Set<SaleItem>()
            .AsNoTracking()
            .Include(si => si.Product)
            .Include(si => si.Sale)
            .Where(si => si.Sale != null &&
                         si.Sale.Status != Common.Enums.SaleStatus.Cancelled &&
                         si.Sale.Status != Common.Enums.SaleStatus.Returned &&
                         si.ProductId.HasValue && si.Product != null)
            .ToListAsync();

        var topSelling = saleItems
            .GroupBy(si => new { ProductId = si.ProductId!.Value, Name = si.Product!.Name })
            .Select(g => (
                ProductId: g.Key.ProductId,
                ProductName: g.Key.Name,
                TotalQuantitySold: g.Sum(si => si.Quantity),
                TotalRevenue: g.Sum(si => si.TotalPrice)
            ))
            .OrderByDescending(x => x.TotalQuantitySold)
            .Take(count)
            .ToList();

        return topSelling;
    }

    public async Task<IEnumerable<(DateTime Date, decimal Amount)>> GetSalesGraphDataAsync(DateTime from, DateTime to)
    {
        var sales = await _dbSet.AsNoTracking()
            .Where(s => s.SaleDate >= from && s.SaleDate <= to && 
                        s.Status != Common.Enums.SaleStatus.Cancelled &&
                        s.Status != Common.Enums.SaleStatus.Returned)
            .Select(s => new { s.SaleDate, s.TotalAmount })
            .ToListAsync();

        var dict = sales
            .GroupBy(s => s.SaleDate.Date)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.TotalAmount));

        var result = new List<(DateTime Date, decimal Amount)>();
        for (var dt = from.Date; dt <= to.Date; dt = dt.AddDays(1))
        {
            result.Add((dt, dict.GetValueOrDefault(dt, 0m)));
        }

        return result;
    }
}
