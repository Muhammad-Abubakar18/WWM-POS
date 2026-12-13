using System;
using System.Collections.Generic;
using POSBilling.Common.Enums;

namespace POSBilling.Data.Models;

public class SupplyShipment
{
    public int Id { get; set; }
    public SupplyType Type { get; set; } = SupplyType.Import;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string PartyName { get; set; } = string.Empty;
    public string? ContactPhone { get; set; }
    public string? CountryOrPort { get; set; }
    public DateTime OrderDate { get; set; } = DateTime.Today;
    public DateTime? DueDate { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    public ShipmentStatus ShipmentStatus { get; set; } = ShipmentStatus.Received;
    public string? Notes { get; set; }
    public int AlertThresholdDays { get; set; } = 3;
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<SupplyShipmentItem> Items { get; set; } = new();
    public List<SupplyHistoryLog> HistoryLogs { get; set; } = new();
}
