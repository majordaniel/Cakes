using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReviewsAndCustomerCare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerReviews_TenantId_CustomerId_OrderId",
                table: "CustomerReviews");

            migrationBuilder.AddColumn<Guid>(
                name: "SupportTicketId",
                table: "OrderIssueReports",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolutionIdempotencyKey",
                table: "CustomerSupportTickets",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolutionNote",
                table: "CustomerSupportTickets",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolutionType",
                table: "CustomerSupportTickets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolvedAtUtc",
                table: "CustomerSupportTickets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SlaDueAtUtc",
                table: "CustomerSupportTickets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsInternal",
                table: "CustomerSupportMessages",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ProductId",
                table: "CustomerReviews",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderIssueReports_TenantId_SupportTicketId",
                table: "OrderIssueReports",
                columns: new[] { "TenantId", "SupportTicketId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSupportTickets_TenantId_Status_SlaDueAtUtc",
                table: "CustomerSupportTickets",
                columns: new[] { "TenantId", "Status", "SlaDueAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReviews_TenantId_CustomerId_OrderId_ProductId",
                table: "CustomerReviews",
                columns: new[] { "TenantId", "CustomerId", "OrderId", "ProductId" },
                unique: true,
                filter: "[ProductId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReviews_TenantId_ProductId",
                table: "CustomerReviews",
                columns: new[] { "TenantId", "ProductId" });

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerReviews_Products_TenantId_ProductId",
                table: "CustomerReviews",
                columns: new[] { "TenantId", "ProductId" },
                principalTable: "Products",
                principalColumns: new[] { "TenantId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_OrderIssueReports_CustomerSupportTickets_TenantId_SupportTicketId",
                table: "OrderIssueReports",
                columns: new[] { "TenantId", "SupportTicketId" },
                principalTable: "CustomerSupportTickets",
                principalColumns: new[] { "TenantId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerReviews_Products_TenantId_ProductId",
                table: "CustomerReviews");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderIssueReports_CustomerSupportTickets_TenantId_SupportTicketId",
                table: "OrderIssueReports");

            migrationBuilder.DropIndex(
                name: "IX_OrderIssueReports_TenantId_SupportTicketId",
                table: "OrderIssueReports");

            migrationBuilder.DropIndex(
                name: "IX_CustomerSupportTickets_TenantId_Status_SlaDueAtUtc",
                table: "CustomerSupportTickets");

            migrationBuilder.DropIndex(
                name: "IX_CustomerReviews_TenantId_CustomerId_OrderId_ProductId",
                table: "CustomerReviews");

            migrationBuilder.DropIndex(
                name: "IX_CustomerReviews_TenantId_ProductId",
                table: "CustomerReviews");

            migrationBuilder.DropColumn(
                name: "SupportTicketId",
                table: "OrderIssueReports");

            migrationBuilder.DropColumn(
                name: "ResolutionIdempotencyKey",
                table: "CustomerSupportTickets");

            migrationBuilder.DropColumn(
                name: "ResolutionNote",
                table: "CustomerSupportTickets");

            migrationBuilder.DropColumn(
                name: "ResolutionType",
                table: "CustomerSupportTickets");

            migrationBuilder.DropColumn(
                name: "ResolvedAtUtc",
                table: "CustomerSupportTickets");

            migrationBuilder.DropColumn(
                name: "SlaDueAtUtc",
                table: "CustomerSupportTickets");

            migrationBuilder.DropColumn(
                name: "IsInternal",
                table: "CustomerSupportMessages");

            migrationBuilder.DropColumn(
                name: "ProductId",
                table: "CustomerReviews");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReviews_TenantId_CustomerId_OrderId",
                table: "CustomerReviews",
                columns: new[] { "TenantId", "CustomerId", "OrderId" },
                unique: true);
        }
    }
}
