using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface ISettingService
{
    Task<string?> GetValueAsync(string key);
    Task SetValueAsync(string key, string value);
    Task<IEnumerable<SettingDto>> GetAllAsync();
}
