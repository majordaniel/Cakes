using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RefundWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [RefundRecords] SET [Status] = N'Requested' WHERE [Status] = N'Pending';");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAtUtc",
                table: "RefundRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByUserId",
                table: "RefundRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecisionIdempotencyKey",
                table: "RefundRecords",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionIdempotencyKey",
                table: "RefundRecords",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionMethod",
                table: "RefundRecords",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionReference",
                table: "RefundRecords",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "RefundRecords",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "RefundRecords",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ProcessedAtUtc",
                table: "RefundRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestHash",
                table: "RefundRecords",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "RefundRecords",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "IX_RefundRecords_TenantId_IdempotencyKey",
                table: "RefundRecords",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_RefundRecords_TenantId_Status_CreatedAt",
                table: "RefundRecords",
                columns: new[] { "TenantId", "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [RefundRecords] SET [Status] = N'Pending' WHERE [Status] = N'Requested';");

            migrationBuilder.DropIndex(
                name: "IX_RefundRecords_TenantId_IdempotencyKey",
                table: "RefundRecords");

            migrationBuilder.DropIndex(
                name: "IX_RefundRecords_TenantId_Status_CreatedAt",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "ApprovedAtUtc",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "DecisionIdempotencyKey",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "ExecutionIdempotencyKey",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "ExecutionMethod",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "ExecutionReference",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "ProcessedAtUtc",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "RequestHash",
                table: "RefundRecords");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "RefundRecords");
        }
    }
}
