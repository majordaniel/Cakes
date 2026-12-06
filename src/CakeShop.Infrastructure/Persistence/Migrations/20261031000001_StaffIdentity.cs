using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261031000001_StaffIdentity")]
public sealed class StaffIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable("Permissions", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Code = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
            Module = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
            Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table => table.PrimaryKey("PK_Permissions", x => x.Id));

        migrationBuilder.CreateTable("Users", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
            Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
            NormalizedEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
            Phone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
            NormalizedPhone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
            PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
            FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            UserType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
            PlatformRole = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
            AccessFailedCount = table.Column<int>(type: "int", nullable: false),
            LockoutEnd = table.Column<DateTime>(type: "datetime2", nullable: true),
            LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_Users", x => x.Id);
            table.ForeignKey("FK_Users_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.SetNull);
        });

        migrationBuilder.CreateTable("Roles", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            Code = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
            Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
            IsSystem = table.Column<bool>(type: "bit", nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_Roles", x => x.Id);
            table.ForeignKey("FK_Roles_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("RefreshTokens", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
            FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
            ReplacedByTokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
            ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_RefreshTokens", x => x.Id);
            table.ForeignKey("FK_RefreshTokens_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.SetNull);
            table.ForeignKey("FK_RefreshTokens_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
        });

        migrationBuilder.CreateTable("LoginAttempts", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
            UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
            NormalizedEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
            IpAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
            Succeeded = table.Column<bool>(type: "bit", nullable: false),
            AttemptedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_LoginAttempts", x => x.Id);
            table.ForeignKey("FK_LoginAttempts_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.SetNull);
            table.ForeignKey("FK_LoginAttempts_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.SetNull);
        });

        migrationBuilder.CreateTable("AuditLogs", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
            UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
            Action = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
            Entity = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
            EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
            BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
            AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
            IpAddress = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
            At = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_AuditLogs", x => x.Id);
            table.ForeignKey("FK_AuditLogs_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.SetNull);
            table.ForeignKey("FK_AuditLogs_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.SetNull);
        });

        migrationBuilder.CreateTable("RolePermissions", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_RolePermissions", x => x.Id);
            table.ForeignKey("FK_RolePermissions_Permissions_PermissionId", x => x.PermissionId, "Permissions", "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_RolePermissions_Roles_RoleId", x => x.RoleId, "Roles", "Id", onDelete: ReferentialAction.Cascade);
            table.ForeignKey("FK_RolePermissions_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
        });

        migrationBuilder.CreateTable("UserRoles", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_UserRoles", x => x.Id);
            table.ForeignKey("FK_UserRoles_Roles_RoleId", x => x.RoleId, "Roles", "Id", onDelete: ReferentialAction.Cascade);
            table.ForeignKey("FK_UserRoles_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_UserRoles_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
        });

        migrationBuilder.CreateTable("UserBranches", table => new
        {
            Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
            IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_UserBranches", x => x.Id);
            table.ForeignKey("FK_UserBranches_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_UserBranches_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
        });

        migrationBuilder.CreateIndex("IX_Permissions_Code", "Permissions", "Code", unique: true);
        migrationBuilder.CreateIndex("IX_Users_TenantId_NormalizedEmail", "Users", new[] { "TenantId", "NormalizedEmail" }, unique: true, filter: "[IsDeleted] = 0");
        migrationBuilder.CreateIndex("IX_Users_TenantId_NormalizedPhone", "Users", new[] { "TenantId", "NormalizedPhone" }, unique: true, filter: "[IsDeleted] = 0 AND [NormalizedPhone] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_Roles_TenantId_Code", "Roles", new[] { "TenantId", "Code" }, unique: true);
        migrationBuilder.CreateIndex("IX_RefreshTokens_TokenHash", "RefreshTokens", "TokenHash", unique: true);
        migrationBuilder.CreateIndex("IX_RefreshTokens_TenantId_UserId_FamilyId", "RefreshTokens", new[] { "TenantId", "UserId", "FamilyId" });
        migrationBuilder.CreateIndex("IX_RefreshTokens_UserId", "RefreshTokens", "UserId");
        migrationBuilder.CreateIndex("IX_LoginAttempts_TenantId_NormalizedEmail_AttemptedAt", "LoginAttempts", new[] { "TenantId", "NormalizedEmail", "AttemptedAt" });
        migrationBuilder.CreateIndex("IX_LoginAttempts_UserId_AttemptedAt", "LoginAttempts", new[] { "UserId", "AttemptedAt" });
        migrationBuilder.CreateIndex("IX_AuditLogs_TenantId_At", "AuditLogs", new[] { "TenantId", "At" });
        migrationBuilder.CreateIndex("IX_AuditLogs_UserId", "AuditLogs", "UserId");
        migrationBuilder.CreateIndex("IX_RolePermissions_TenantId_RoleId_PermissionId", "RolePermissions", new[] { "TenantId", "RoleId", "PermissionId" }, unique: true);
        migrationBuilder.CreateIndex("IX_RolePermissions_PermissionId", "RolePermissions", "PermissionId");
        migrationBuilder.CreateIndex("IX_RolePermissions_RoleId", "RolePermissions", "RoleId");
        migrationBuilder.CreateIndex("IX_UserRoles_TenantId_UserId_RoleId", "UserRoles", new[] { "TenantId", "UserId", "RoleId" }, unique: true);
        migrationBuilder.CreateIndex("IX_UserRoles_RoleId", "UserRoles", "RoleId");
        migrationBuilder.CreateIndex("IX_UserRoles_UserId", "UserRoles", "UserId");
        migrationBuilder.CreateIndex("IX_UserBranches_TenantId_UserId_BranchId", "UserBranches", new[] { "TenantId", "UserId", "BranchId" }, unique: true);
        migrationBuilder.CreateIndex("IX_UserBranches_UserId", "UserBranches", "UserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("AuditLogs");
        migrationBuilder.DropTable("LoginAttempts");
        migrationBuilder.DropTable("RefreshTokens");
        migrationBuilder.DropTable("UserBranches");
        migrationBuilder.DropTable("UserRoles");
        migrationBuilder.DropTable("RolePermissions");
        migrationBuilder.DropTable("Permissions");
        migrationBuilder.DropTable("Roles");
        migrationBuilder.DropTable("Users");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        AppDbContextModelSnapshot.BuildSnapshotModel(modelBuilder);
}
