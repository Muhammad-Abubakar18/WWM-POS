using System;
using POSBilling.Common.Enums;

namespace POSBilling.Data.Models;

public class SupplyHistoryLog
{
    public int Id { get; set; }
    public int SupplyShipmentId { get; set; }
    public SupplyShipment? SupplyShipment { get; set; }

    public SupplyType Type { get; set; } = SupplyType.Import;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string PartyName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public string Status { get; set; } = "Logged";
    public string? HandledBy { get; set; }
    public string? Notes { get; set; }
    public DateTime LoggedAt { get; set; } = DateTime.Now;
}
