using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotificationEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeduplicationKey",
                table: "NotificationLogs",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_TenantId_DeduplicationKey",
                table: "NotificationLogs",
                columns: new[] { "TenantId", "DeduplicationKey" },
                unique: true,
                filter: "[DeduplicationKey] IS NOT NULL AND [IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationLogs_TenantId_DeduplicationKey",
                table: "NotificationLogs");

            migrationBuilder.DropColumn(
                name: "DeduplicationKey",
                table: "NotificationLogs");
        }
    }
}
