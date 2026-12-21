using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using POSBilling.Data.Models;

namespace POSBilling.Data.Configurations;

public class SalesmanLedgerEntryConfiguration : IEntityTypeConfiguration<SalesmanLedgerEntry>
{
    public void Configure(EntityTypeBuilder<SalesmanLedgerEntry> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Amount).HasColumnType("decimal(18,2)");
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder.HasOne(e => e.Salesman)
               .WithMany(s => s.LedgerEntries)
               .HasForeignKey(e => e.SalesmanId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Expense)
               .WithMany()
               .HasForeignKey(e => e.ExpenseId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
