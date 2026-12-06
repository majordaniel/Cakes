using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261101000001_CustomerIdentity")]
public sealed class CustomerIdentity : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("CustomerAccounts", t => new
        {
            Id = t.Column<Guid>("uniqueidentifier", nullable: false), Email = t.Column<string>("nvarchar(320)", maxLength: 320, nullable: true),
            NormalizedEmail = t.Column<string>("nvarchar(320)", maxLength: 320, nullable: true), Phone = t.Column<string>("nvarchar(20)", maxLength: 20, nullable: true),
            NormalizedPhone = t.Column<string>("nvarchar(20)", maxLength: 20, nullable: true), PasswordHash = t.Column<string>("nvarchar(512)", maxLength: 512, nullable: true),
            FullName = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: false), EmailVerifiedAt = t.Column<DateTime>("datetime2", nullable: true),
            PhoneVerifiedAt = t.Column<DateTime>("datetime2", nullable: true), TwoFactorEnabled = t.Column<bool>("bit", nullable: false),
            Status = t.Column<string>("nvarchar(24)", maxLength: 24, nullable: false), LastLoginAt = t.Column<DateTime>("datetime2", nullable: true),
            CreatedAt = t.Column<DateTime>("datetime2", nullable: false), CreatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = t.Column<DateTime>("datetime2", nullable: true), UpdatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = t.Column<bool>("bit", nullable: false), DeletedAt = t.Column<DateTime>("datetime2", nullable: true)
        }, constraints: t => t.PrimaryKey("PK_CustomerAccounts", x => x.Id));

        m.CreateTable("Customers", t => new
        {
            Id = t.Column<Guid>("uniqueidentifier", nullable: false), TenantId = t.Column<Guid>("uniqueidentifier", nullable: false),
            CustomerAccountId = t.Column<Guid>("uniqueidentifier", nullable: true), Name = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: false),
            Phone = t.Column<string>("nvarchar(20)", maxLength: 20, nullable: true), Email = t.Column<string>("nvarchar(320)", maxLength: 320, nullable: true),
            Birthday = t.Column<DateOnly>("date", nullable: true), MarketingConsent = t.Column<bool>("bit", nullable: false),
            JoinedAt = t.Column<DateTime>("datetime2", nullable: false), Status = t.Column<string>("nvarchar(24)", maxLength: 24, nullable: false),
            Notes = t.Column<string>("nvarchar(2000)", maxLength: 2000, nullable: true), Tags = t.Column<string>("nvarchar(1000)", maxLength: 1000, nullable: true),
            CreatedAt = t.Column<DateTime>("datetime2", nullable: false), CreatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = t.Column<DateTime>("datetime2", nullable: true), UpdatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = t.Column<bool>("bit", nullable: false), DeletedAt = t.Column<DateTime>("datetime2", nullable: true)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_Customers", x => x.Id);
            t.ForeignKey("FK_Customers_CustomerAccounts_CustomerAccountId", x => x.CustomerAccountId, "CustomerAccounts", "Id", onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_Customers_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        m.CreateTable("CustomerLogins", t => new
        {
            Id = t.Column<Guid>("uniqueidentifier", nullable: false), CustomerAccountId = t.Column<Guid>("uniqueidentifier", nullable: false),
            Provider = t.Column<string>("nvarchar(40)", maxLength: 40, nullable: false), ProviderKey = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: false),
            CreatedAt = t.Column<DateTime>("datetime2", nullable: false), CreatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = t.Column<DateTime>("datetime2", nullable: true), UpdatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = t.Column<bool>("bit", nullable: false), DeletedAt = t.Column<DateTime>("datetime2", nullable: true)
        }, constraints: t => { t.PrimaryKey("PK_CustomerLogins", x => x.Id); t.ForeignKey("FK_CustomerLogins_CustomerAccounts_CustomerAccountId", x => x.CustomerAccountId, "CustomerAccounts", "Id", onDelete: ReferentialAction.Cascade); });

        m.CreateTable("CustomerRefreshTokens", t => new
        {
            Id = t.Column<Guid>("uniqueidentifier", nullable: false), TenantId = t.Column<Guid>("uniqueidentifier", nullable: false),
            CustomerAccountId = t.Column<Guid>("uniqueidentifier", nullable: false), CustomerId = t.Column<Guid>("uniqueidentifier", nullable: false),
            FamilyId = t.Column<Guid>("uniqueidentifier", nullable: false), TokenHash = t.Column<string>("nvarchar(64)", maxLength: 64, nullable: false),
            ReplacedByTokenHash = t.Column<string>("nvarchar(64)", maxLength: 64, nullable: true), DeviceInfo = t.Column<string>("nvarchar(512)", maxLength: 512, nullable: true),
            ExpiresAt = t.Column<DateTime>("datetime2", nullable: false), RevokedAt = t.Column<DateTime>("datetime2", nullable: true),
            CreatedAt = t.Column<DateTime>("datetime2", nullable: false), CreatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = t.Column<DateTime>("datetime2", nullable: true), UpdatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = t.Column<bool>("bit", nullable: false), DeletedAt = t.Column<DateTime>("datetime2", nullable: true)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_CustomerRefreshTokens", x => x.Id);
            t.ForeignKey("FK_CustomerRefreshTokens_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_CustomerRefreshTokens_CustomerAccounts_CustomerAccountId", x => x.CustomerAccountId, "CustomerAccounts", "Id", onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_CustomerRefreshTokens_Customers_CustomerId", x => x.CustomerId, "Customers", "Id", onDelete: ReferentialAction.Restrict);
        });

        m.CreateTable("CustomerOtps", t => new
        {
            Id = t.Column<Guid>("uniqueidentifier", nullable: false), CustomerAccountId = t.Column<Guid>("uniqueidentifier", nullable: true),
            Destination = t.Column<string>("nvarchar(320)", maxLength: 320, nullable: false),
            Purpose = t.Column<string>("nvarchar(40)", maxLength: 40, nullable: false), CodeHash = t.Column<string>("nvarchar(64)", maxLength: 64, nullable: false),
            ExpiresAt = t.Column<DateTime>("datetime2", nullable: false), UsedAt = t.Column<DateTime>("datetime2", nullable: true), FailedAttempts = t.Column<int>("int", nullable: false),
            CreatedAt = t.Column<DateTime>("datetime2", nullable: false), CreatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = t.Column<DateTime>("datetime2", nullable: true), UpdatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = t.Column<bool>("bit", nullable: false), DeletedAt = t.Column<DateTime>("datetime2", nullable: true)
        }, constraints: t => { t.PrimaryKey("PK_CustomerOtps", x => x.Id); });

        m.CreateTable("HubSsoCodes", t => new
        {
            Id = t.Column<Guid>("uniqueidentifier", nullable: false), CustomerAccountId = t.Column<Guid>("uniqueidentifier", nullable: false),
            TargetTenantId = t.Column<Guid>("uniqueidentifier", nullable: false), CodeHash = t.Column<string>("nvarchar(64)", maxLength: 64, nullable: false),
            ExpiresAt = t.Column<DateTime>("datetime2", nullable: false), UsedAt = t.Column<DateTime>("datetime2", nullable: true),
            CreatedAt = t.Column<DateTime>("datetime2", nullable: false), CreatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = t.Column<DateTime>("datetime2", nullable: true), UpdatedBy = t.Column<string>("nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = t.Column<bool>("bit", nullable: false), DeletedAt = t.Column<DateTime>("datetime2", nullable: true)
        }, constraints: t => { t.PrimaryKey("PK_HubSsoCodes", x => x.Id); t.ForeignKey("FK_HubSsoCodes_Tenants_TargetTenantId", x => x.TargetTenantId, "Tenants", "Id", onDelete: ReferentialAction.Cascade); });

        m.CreateIndex("IX_CustomerAccounts_NormalizedEmail", "CustomerAccounts", "NormalizedEmail", unique: true, filter: "[IsDeleted] = 0 AND [NormalizedEmail] IS NOT NULL");
        m.CreateIndex("IX_CustomerAccounts_NormalizedPhone", "CustomerAccounts", "NormalizedPhone", unique: true, filter: "[IsDeleted] = 0 AND [NormalizedPhone] IS NOT NULL");
        m.CreateIndex("IX_Customers_TenantId_CustomerAccountId", "Customers", new[] { "TenantId", "CustomerAccountId" }, unique: true, filter: "[CustomerAccountId] IS NOT NULL AND [IsDeleted] = 0");
        m.CreateIndex("IX_CustomerLogins_Provider_ProviderKey", "CustomerLogins", new[] { "Provider", "ProviderKey" }, unique: true);
        m.CreateIndex("IX_CustomerLogins_CustomerAccountId", "CustomerLogins", "CustomerAccountId");
        m.CreateIndex("IX_CustomerRefreshTokens_TokenHash", "CustomerRefreshTokens", "TokenHash", unique: true);
        m.CreateIndex("IX_CustomerRefreshTokens_TenantId_CustomerAccountId_FamilyId", "CustomerRefreshTokens", new[] { "TenantId", "CustomerAccountId", "FamilyId" });
        m.CreateIndex("IX_CustomerRefreshTokens_CustomerId", "CustomerRefreshTokens", "CustomerId");
        m.CreateIndex("IX_CustomerOtps_Destination_Purpose_ExpiresAt", "CustomerOtps", new[] { "Destination", "Purpose", "ExpiresAt" });
        m.CreateIndex("IX_HubSsoCodes_CodeHash", "HubSsoCodes", "CodeHash", unique: true);
        m.CreateIndex("IX_HubSsoCodes_CustomerAccountId_TargetTenantId_ExpiresAt", "HubSsoCodes", new[] { "CustomerAccountId", "TargetTenantId", "ExpiresAt" });
        m.CreateIndex("IX_HubSsoCodes_TargetTenantId", "HubSsoCodes", "TargetTenantId");
        m.CreateIndex("IX_Customers_CustomerAccountId", "Customers", "CustomerAccountId");
        m.CreateIndex("IX_Customers_TenantId", "Customers", "TenantId");
        m.CreateIndex("IX_CustomerRefreshTokens_TenantId", "CustomerRefreshTokens", "TenantId");
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("CustomerOtps"); m.DropTable("CustomerRefreshTokens"); m.DropTable("CustomerLogins");
        m.DropTable("HubSsoCodes"); m.DropTable("Customers"); m.DropTable("CustomerAccounts");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => AppDbContextModelSnapshot.BuildSnapshotModel(modelBuilder);
}
