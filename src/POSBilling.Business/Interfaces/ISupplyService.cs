using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using POSBilling.Business.DTOs;
using POSBilling.Common.Enums;

namespace POSBilling.Business.Interfaces;

public interface ISupplyService
{
    Task<List<SupplyShipmentDto>> GetAllShipmentsAsync(SupplyType? type = null);
    Task<SupplyShipmentDto?> GetShipmentByIdAsync(int id);
    Task<SupplyShipmentDto?> GetShipmentByInvoiceAsync(string invoiceNumber);
    Task<SupplyShipmentDto> CreateShipmentAsync(SupplyShipmentDto dto);
    Task<SupplyShipmentDto> UpdateShipmentAsync(SupplyShipmentDto dto);
    Task<bool> DeleteShipmentAsync(int id);
    Task<bool> RecordPaymentAsync(int shipmentId, decimal amountPaid, string? handledBy, string? notes);
    Task<List<SupplyHistoryLogDto>> GetHistoryLogsAsync(SupplyType? type = null, DateTime? from = null, DateTime? to = null);
    Task<List<SupplyShipmentDto>> GetDueAlertShipmentsAsync(SupplyType? type = null);
    Task<string> GenerateNextInvoiceNumberAsync(SupplyType type);
}
