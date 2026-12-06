using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261031000000_TenantFoundation")]
public sealed class TenantFoundation : Migration
{
    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        TenantFoundationModel.Build(modelBuilder);

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Tenants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            }, constraints: table => table.PrimaryKey("PK_Tenants", x => x.Id));

        migrationBuilder.CreateTable(
            name: "TenantDomains",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Host = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: false),
                IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                IsVerified = table.Column<bool>(type: "bit", nullable: false),
                SslStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            }, constraints: table =>
            {
                table.PrimaryKey("PK_TenantDomains", x => x.Id);
                table.ForeignKey("FK_TenantDomains_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TenantSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Key = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Value = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            }, constraints: table =>
            {
                table.PrimaryKey("PK_TenantSettings", x => x.Id);
                table.ForeignKey("FK_TenantSettings_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TenantThemes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LogoUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                FaviconUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                PrimaryColor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                SecondaryColor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                HeadingFont = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                BodyFont = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                SeoTitle = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                SeoDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                ContactEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                ContactPhone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                SocialLinksJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            }, constraints: table =>
            {
                table.PrimaryKey("PK_TenantThemes", x => x.Id);
                table.ForeignKey("FK_TenantThemes_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_Tenants_Slug", "Tenants", "Slug", unique: true);
        migrationBuilder.CreateIndex("IX_TenantDomains_Host", "TenantDomains", "Host", unique: true, filter: "[IsDeleted] = 0");
        migrationBuilder.CreateIndex("IX_TenantDomains_TenantId_IsPrimary", "TenantDomains", new[] { "TenantId", "IsPrimary" });
        migrationBuilder.CreateIndex("IX_TenantSettings_TenantId_Key", "TenantSettings", new[] { "TenantId", "Key" }, unique: true);
        migrationBuilder.CreateIndex("IX_TenantThemes_TenantId", "TenantThemes", "TenantId", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("TenantDomains");
        migrationBuilder.DropTable("TenantSettings");
        migrationBuilder.DropTable("TenantThemes");
        migrationBuilder.DropTable("Tenants");
    }
}
