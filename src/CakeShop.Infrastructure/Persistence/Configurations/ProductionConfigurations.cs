using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class ProductionTicketConfiguration : IEntityTypeConfiguration<ProductionTicket>
{
    public void Configure(EntityTypeBuilder<ProductionTicket> b)
    {
        b.ToTable("ProductionTickets", t => t.HasCheckConstraint("CK_ProductionTickets_Quantity", "[Quantity] > 0"));
        b.Property(x => x.OrderNumberSnapshot).HasMaxLength(40).IsRequired();
        b.Property(x => x.ProductNameSnapshot).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.OptionsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ReferenceImagesJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.MessageOnCake).HasMaxLength(500);
        b.Property(x => x.DesignNotes).HasMaxLength(2000);
        b.Property(x => x.Allergens).HasMaxLength(1000);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OrderItemId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.Status, x.DueDate, x.DueTime });
        b.HasIndex(x => new { x.TenantId, x.AssignedBakerUserId, x.Status, x.DueDate });
        b.HasIndex(x => new { x.TenantId, x.AssignedDecoratorUserId, x.Status, x.DueDate });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<OrderItem>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderItemId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductionStatusHistoryConfiguration : IEntityTypeConfiguration<ProductionStatusHistory>
{
    public void Configure(EntityTypeBuilder<ProductionStatusHistory> b)
    {
        b.ToTable("ProductionStatusHistory");
        b.Property(x => x.PreviousStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.ProductionTicketId, x.ChangedAtUtc });
        b.HasOne<ProductionTicket>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductionTicketId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}
