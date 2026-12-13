using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using POSBilling.Data.Models;

namespace POSBilling.Data.Configurations;

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.HasKey(pv => pv.Id);
        builder.Property(pv => pv.Size).HasMaxLength(50);
        builder.Property(pv => pv.Color).HasMaxLength(50);
        builder.Property(pv => pv.Sku).HasMaxLength(100);
        builder.Property(pv => pv.AdditionalPrice).HasColumnType("decimal(18,2)");
        builder.Property(pv => pv.PurchasePrice).HasColumnType("decimal(18,2)");

        builder.HasOne(pv => pv.Product)
               .WithMany(p => p.ProductVariants)
               .HasForeignKey(pv => pv.ProductId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
