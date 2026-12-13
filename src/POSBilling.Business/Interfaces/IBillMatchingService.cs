using System.Collections.Generic;
using System.Threading.Tasks;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IBillMatchingService
{
    Task MatchOcrItemsWithProductsAsync(List<OcrParsedItemDto> items, int? supplierId = null);
    Task MemorizeProductAliasAsync(int productId, string aliasText, int? supplierId = null);
}
