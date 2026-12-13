using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace POSBilling.Business.Services;

public class SettingService : ISettingService
{
    private readonly POSBillingDbContext _context;

    public SettingService(POSBillingDbContext context)
    {
        _context = context;
    }

    public async Task<string?> GetValueAsync(string key)
    {
        var setting = await _context.Settings.FirstOrDefaultAsync(s => s.Key == key);
        return setting?.Value;
    }

    public async Task SetValueAsync(string key, string value)
    {
        var setting = await _context.Settings.FirstOrDefaultAsync(s => s.Key == key);
        if (setting == null)
        {
            _context.Settings.Add(new Setting { Key = key, Value = value, UpdatedAt = DateTime.Now });
        }
        else
        {
            setting.Value = value;
            setting.UpdatedAt = DateTime.Now;
        }
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<SettingDto>> GetAllAsync()
    {
        return await _context.Settings
            .Select(s => new SettingDto(s.Key, s.Value, s.Description))
            .ToListAsync();
    }
}
