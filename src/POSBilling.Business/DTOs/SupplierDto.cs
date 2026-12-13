using System;
using POSBilling.Data.Models;

namespace POSBilling.Business.DTOs;

public class SupplierDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? SupplierOf { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal TotalPendingAmount { get; set; }
    public decimal RemainingAmount => TotalPendingAmount;
    public DateTime? DueDate { get; set; }
    public int DueDateAlertDays { get; set; } = 2;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }

    public string TotalAmountFormatted => $"PKR {TotalAmount:N0}";
    public string TotalPaidAmountFormatted => $"PKR {TotalPaidAmount:N0}";
    public string TotalPendingAmountFormatted => $"PKR {TotalPendingAmount:N0}";
    public string RemainingAmountFormatted => TotalPendingAmountFormatted;
    public string DueDateFormatted => DueDate.HasValue ? DueDate.Value.ToString("yyyy-MM-dd") : "—";
    
    public int? DaysRemaining => DueDate.HasValue 
        ? (int)Math.Ceiling((DueDate.Value.Date - DateTime.Today).TotalDays) 
        : null;

    public bool IsPaymentAlertTriggered => TotalPendingAmount > 0 
        && DueDate.HasValue 
        && DaysRemaining.HasValue 
        && DaysRemaining.Value <= DueDateAlertDays;

    public string RemainingDaysText
    {
        get
        {
            if (TotalPendingAmount <= 0) return "No Pending";
            if (!DueDate.HasValue) return "No Due Date";
            
            int days = DaysRemaining ?? 0;
            if (days < 0) return $"⚠️ Overdue by {Math.Abs(days)} day(s)";
            if (days == 0) return "⚠️ Due Today!";
            return $"⏰ {days} day(s) left";
        }
    }

    public string AlertStatusText => RemainingDaysText;

    public static SupplierDto FromEntity(Supplier entity)
    {
        decimal totalAmt = entity.TotalAmount;
        if (totalAmt == 0 && (entity.TotalPaidAmount > 0 || entity.TotalPendingAmount > 0))
        {
            totalAmt = entity.TotalPaidAmount + entity.TotalPendingAmount;
        }

        return new SupplierDto
        {
            Id = entity.Id,
            Name = entity.Name,
            SupplierOf = entity.SupplierOf,
            Phone = entity.Phone,
            Address = entity.Address,
            TotalAmount = totalAmt,
            TotalPaidAmount = entity.TotalPaidAmount,
            TotalPendingAmount = entity.TotalPendingAmount,
            DueDate = entity.DueDate,
            DueDateAlertDays = entity.DueDateAlertDays <= 0 ? 2 : entity.DueDateAlertDays,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public Supplier ToEntity()
    {
        decimal totalAmt = TotalAmount;
        if (totalAmt == 0 && (TotalPaidAmount > 0 || TotalPendingAmount > 0))
        {
            totalAmt = TotalPaidAmount + TotalPendingAmount;
        }

        return new Supplier
        {
            Id = Id,
            Name = Name,
            SupplierOf = SupplierOf,
            Phone = Phone,
            Address = Address,
            TotalAmount = totalAmt,
            TotalPaidAmount = TotalPaidAmount,
            TotalPendingAmount = TotalPendingAmount,
            DueDate = DueDate,
            DueDateAlertDays = DueDateAlertDays <= 0 ? 2 : DueDateAlertDays,
            IsActive = IsActive,
            CreatedAt = CreatedAt
        };
    }
}
