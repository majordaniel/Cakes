using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CollectionPrintLogDeleteBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CollectionSlipPrintLogs_Orders_TenantId_OrderId",
                table: "CollectionSlipPrintLogs");

            migrationBuilder.AddForeignKey(
                name: "FK_CollectionSlipPrintLogs_Orders_TenantId_OrderId",
                table: "CollectionSlipPrintLogs",
                columns: new[] { "TenantId", "OrderId" },
                principalTable: "Orders",
                principalColumns: new[] { "TenantId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CollectionSlipPrintLogs_Orders_TenantId_OrderId",
                table: "CollectionSlipPrintLogs");

            migrationBuilder.AddForeignKey(
                name: "FK_CollectionSlipPrintLogs_Orders_TenantId_OrderId",
                table: "CollectionSlipPrintLogs",
                columns: new[] { "TenantId", "OrderId" },
                principalTable: "Orders",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
