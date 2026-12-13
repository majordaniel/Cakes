using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class ImpersonationSessionConfiguration : IEntityTypeConfiguration<ImpersonationSession>
{
    public void Configure(EntityTypeBuilder<ImpersonationSession> builder)
    {
        builder.ToTable("ImpersonationSessions");
        builder.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        builder.HasIndex(x => new { x.RealUserId, x.StartedAt });
        builder.HasIndex(x => new { x.ImpersonatedUserId, x.ExpiresAt });
        builder.HasIndex(x => new { x.TenantId, x.ExpiresAt });
    }
}

public sealed class PlatformUserInviteConfiguration : IEntityTypeConfiguration<PlatformUserInvite>
{
    public void Configure(EntityTypeBuilder<PlatformUserInvite> builder)
    {
        builder.ToTable("PlatformUserInvites");
        builder.Property(x => x.Email).HasMaxLength(320).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PlatformRole).HasMaxLength(40).IsRequired();
        builder.Property(x => x.InviteTokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(x => new { x.NormalizedEmail, x.AcceptedAt });
    }
}
