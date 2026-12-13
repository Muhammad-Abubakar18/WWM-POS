using System;
using POSBilling.Data.Models;

namespace POSBilling.Business.DTOs;

public class SupplierHistoryDto
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string? SupplierOf { get; set; }
    public string? Phone { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ClearedAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public string? ReceivedBy { get; set; }
    public DateTime ClearedAt { get; set; } = DateTime.Now;
    public string Status { get; set; } = "Cleared";

    public string TotalAmountFormatted => $"PKR {TotalAmount:N0}";
    public string ClearedAmountFormatted => $"PKR {ClearedAmount:N0}";
    public string RemainingAmountFormatted => $"PKR {RemainingAmount:N0}";
    public string TotalPaidAmountFormatted => $"PKR {TotalPaidAmount:N0}";
    public string ReceivedByDisplay => string.IsNullOrWhiteSpace(ReceivedBy) ? "—" : ReceivedBy;
    public string ClearedAtFormatted => ClearedAt.ToString("yyyy-MM-dd HH:mm");

    public static SupplierHistoryDto FromEntity(SupplierHistory entity)
    {
        decimal totalAmt = entity.TotalAmount;
        if (totalAmt == 0 && (entity.TotalPaidAmount > 0 || entity.RemainingAmount > 0))
        {
            totalAmt = entity.TotalPaidAmount + entity.RemainingAmount;
        }

        return new SupplierHistoryDto
        {
            Id = entity.Id,
            SupplierId = entity.SupplierId,
            SupplierName = entity.SupplierName,
            SupplierOf = entity.SupplierOf,
            Phone = entity.Phone,
            TotalAmount = totalAmt,
            ClearedAmount = entity.ClearedAmount,
            RemainingAmount = entity.RemainingAmount,
            TotalPaidAmount = entity.TotalPaidAmount,
            ReceivedBy = entity.ReceivedBy,
            ClearedAt = entity.ClearedAt,
            Status = entity.Status
        };
    }

    public SupplierHistory ToEntity()
    {
        decimal totalAmt = TotalAmount;
        if (totalAmt == 0 && (TotalPaidAmount > 0 || RemainingAmount > 0))
        {
            totalAmt = TotalPaidAmount + RemainingAmount;
        }

        return new SupplierHistory
        {
            Id = Id,
            SupplierId = SupplierId,
            SupplierName = SupplierName,
            SupplierOf = SupplierOf,
            Phone = Phone,
            TotalAmount = totalAmt,
            ClearedAmount = ClearedAmount,
            RemainingAmount = RemainingAmount,
            TotalPaidAmount = TotalPaidAmount,
            ReceivedBy = ReceivedBy,
            ClearedAt = ClearedAt,
            Status = Status
        };
    }
}
