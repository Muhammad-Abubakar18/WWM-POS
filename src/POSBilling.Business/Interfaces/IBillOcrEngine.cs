using System.Threading.Tasks;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Interfaces;

public interface IBillOcrEngine
{
    Task<OcrScanResultDto> ScanBillAsync(string imagePath);
}
