using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class CustomerAccountConfiguration : IEntityTypeConfiguration<CustomerAccount>
{
    public void Configure(EntityTypeBuilder<CustomerAccount> b)
    {
        b.ToTable("CustomerAccounts");
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.NormalizedEmail).HasMaxLength(320);
        b.Property(x => x.PendingEmail).HasMaxLength(320);
        b.Property(x => x.NormalizedPendingEmail).HasMaxLength(320);
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.NormalizedPhone).HasMaxLength(20);
        b.Property(x => x.PendingPhone).HasMaxLength(20);
        b.Property(x => x.NormalizedPendingPhone).HasMaxLength(20);
        b.Property(x => x.PasswordHash).HasMaxLength(512);
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.SecurityVersion).HasDefaultValue(0);
        b.HasIndex(x => x.NormalizedEmail).IsUnique().HasFilter("[IsDeleted] = 0 AND [NormalizedEmail] IS NOT NULL");
        b.HasIndex(x => x.NormalizedPhone).IsUnique().HasFilter("[IsDeleted] = 0 AND [NormalizedPhone] IS NOT NULL");
        b.HasIndex(x => x.NormalizedPendingEmail).IsUnique().HasFilter("[IsDeleted] = 0 AND [NormalizedPendingEmail] IS NOT NULL");
        b.HasIndex(x => x.NormalizedPendingPhone).IsUnique().HasFilter("[IsDeleted] = 0 AND [NormalizedPendingPhone] IS NOT NULL");
    }
}

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable("Customers");
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.Tags).HasMaxLength(1000);
        b.Property(x => x.TermsVersion).HasMaxLength(40);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasOne<CustomerAccount>().WithMany().HasForeignKey(x => x.CustomerAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.CustomerAccountId }).IsUnique()
            .HasFilter("[CustomerAccountId] IS NOT NULL AND [IsDeleted] = 0");
    }
}

public sealed class CustomerLoginConfiguration : IEntityTypeConfiguration<CustomerLogin>
{
    public void Configure(EntityTypeBuilder<CustomerLogin> b)
    {
        b.ToTable("CustomerLogins");
        b.Property(x => x.Provider).HasMaxLength(40).IsRequired();
        b.Property(x => x.ProviderKey).HasMaxLength(200).IsRequired();
        b.HasIndex(x => new { x.Provider, x.ProviderKey }).IsUnique();
        b.HasIndex(x => x.CustomerAccountId);
    }
}

public sealed class CustomerRefreshTokenConfiguration : IEntityTypeConfiguration<CustomerRefreshToken>
{
    public void Configure(EntityTypeBuilder<CustomerRefreshToken> b)
    {
        b.ToTable("CustomerRefreshTokens");
        b.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ReplacedByTokenHash).HasMaxLength(64);
        b.Property(x => x.DeviceInfo).HasMaxLength(512);
        b.Property(x => x.SecurityVersionSnapshot).HasDefaultValue(0);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.CustomerAccountId, x.FamilyId });
        b.HasOne<CustomerAccount>().WithMany().HasForeignKey(x => x.CustomerAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerOtpConfiguration : IEntityTypeConfiguration<CustomerOtp>
{
    public void Configure(EntityTypeBuilder<CustomerOtp> b)
    {
        b.ToTable("CustomerOtps");
        b.Property(x => x.Destination).HasMaxLength(320).IsRequired();
        b.Property(x => x.Purpose).HasMaxLength(40).IsRequired();
        b.Property(x => x.CodeHash).HasMaxLength(64).IsRequired();
        b.HasIndex(x => new { x.Destination, x.Purpose, x.ExpiresAt });
    }
}

public sealed class HubSsoCodeConfiguration : IEntityTypeConfiguration<HubSsoCode>
{
    public void Configure(EntityTypeBuilder<HubSsoCode> b)
    {
        b.ToTable("HubSsoCodes");
        b.Property(x => x.CodeHash).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.CodeHash).IsUnique();
        b.HasIndex(x => new { x.CustomerAccountId, x.TargetTenantId, x.ExpiresAt });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TargetTenantId).OnDelete(DeleteBehavior.Cascade);
    }
}
