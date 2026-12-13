using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class TenantDomainConfiguration : IEntityTypeConfiguration<TenantDomain>
{
    public void Configure(EntityTypeBuilder<TenantDomain> builder)
    {
        builder.ToTable("TenantDomains");
        builder.Property(x => x.Host).HasMaxLength(253).IsRequired();
        builder.Property(x => x.SslStatus).HasMaxLength(30).IsRequired();
        builder.Property(x => x.VerificationToken).HasMaxLength(128).IsRequired();
        builder.Property(x => x.VerificationMethod).HasMaxLength(30).IsRequired();
        builder.HasIndex(x => x.Host).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(x => new { x.TenantId, x.IsPrimary });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
