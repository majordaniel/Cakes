using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupportMessageCustomerDeleteBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerSupportMessages_Customers_TenantId_CustomerId",
                table: "CustomerSupportMessages");

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerSupportMessages_Customers_TenantId_CustomerId",
                table: "CustomerSupportMessages",
                columns: new[] { "TenantId", "CustomerId" },
                principalTable: "Customers",
                principalColumns: new[] { "TenantId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerSupportMessages_Customers_TenantId_CustomerId",
                table: "CustomerSupportMessages");

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerSupportMessages_Customers_TenantId_CustomerId",
                table: "CustomerSupportMessages",
                columns: new[] { "TenantId", "CustomerId" },
                principalTable: "Customers",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
