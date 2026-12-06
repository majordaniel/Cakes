using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductionTicketDeleteBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductionTickets_OrderItems_TenantId_OrderItemId",
                table: "ProductionTickets");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductionTickets_OrderItems_TenantId_OrderItemId",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "OrderItemId" },
                principalTable: "OrderItems",
                principalColumns: new[] { "TenantId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductionTickets_OrderItems_TenantId_OrderItemId",
                table: "ProductionTickets");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductionTickets_OrderItems_TenantId_OrderItemId",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "OrderItemId" },
                principalTable: "OrderItems",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
