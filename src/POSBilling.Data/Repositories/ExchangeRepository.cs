using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Data.Repositories;

public class ExchangeRepository : IExchangeRepository
{
    private readonly POSBillingDbContext _context;

    public ExchangeRepository(POSBillingDbContext context) => _context = context;

    public async Task<IEnumerable<Exchange>> GetAllAsync()
        => await _context.Exchanges
            .AsNoTracking()
            .Include(e => e.OriginalProduct)
            .Include(e => e.NewProduct)
            .Include(e => e.Customer)
            .OrderByDescending(e => e.ExchangeDate)
            .ToListAsync();

    public async Task<Exchange?> GetByIdAsync(int id)
        => await _context.Exchanges
            .AsNoTracking()
            .Include(e => e.OriginalProduct)
            .Include(e => e.NewProduct)
            .Include(e => e.Customer)
            .FirstOrDefaultAsync(e => e.Id == id);

    public async Task<IEnumerable<Exchange>> GetByCustomerAsync(int customerId)
        => await _context.Exchanges
            .AsNoTracking()
            .Include(e => e.OriginalProduct)
            .Include(e => e.NewProduct)
            .Where(e => e.CustomerId == customerId)
            .OrderByDescending(e => e.ExchangeDate)
            .ToListAsync();

    public async Task<Exchange> AddAsync(Exchange exchange)
    {
        _context.Exchanges.Add(exchange);
        await _context.SaveChangesAsync();
        return exchange;
    }
}
