using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductionTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductionTickets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedBakerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedDecoratorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OrderNumberSnapshot = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ProductNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IsUrgent = table.Column<bool>(type: "bit", nullable: false),
                    OptionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MessageOnCake = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DesignNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Allergens = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReferenceImagesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionTickets", x => x.Id);
                    table.UniqueConstraint("AK_ProductionTickets_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_ProductionTickets_Quantity", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_ProductionTickets_Branches_TenantId_BranchId",
                        columns: x => new { x.TenantId, x.BranchId },
                        principalTable: "Branches",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductionTickets_OrderItems_TenantId_OrderItemId",
                        columns: x => new { x.TenantId, x.OrderItemId },
                        principalTable: "OrderItems",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.NoAction);
                    table.ForeignKey(
                        name: "FK_ProductionTickets_Orders_TenantId_OrderId",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalTable: "Orders",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductionTickets_Products_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalTable: "Products",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductionStatusHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductionTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    NewStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionStatusHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductionStatusHistory_ProductionTickets_TenantId_ProductionTicketId",
                        columns: x => new { x.TenantId, x.ProductionTicketId },
                        principalTable: "ProductionTickets",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionStatusHistory_TenantId_ProductionTicketId_ChangedAtUtc",
                table: "ProductionStatusHistory",
                columns: new[] { "TenantId", "ProductionTicketId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTickets_TenantId_AssignedBakerUserId_Status_DueDate",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "AssignedBakerUserId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTickets_TenantId_AssignedDecoratorUserId_Status_DueDate",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "AssignedDecoratorUserId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTickets_TenantId_BranchId_Status_DueDate_DueTime",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "BranchId", "Status", "DueDate", "DueTime" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTickets_TenantId_OrderId",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTickets_TenantId_OrderItemId",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "OrderItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTickets_TenantId_ProductId",
                table: "ProductionTickets",
                columns: new[] { "TenantId", "ProductId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductionStatusHistory");

            migrationBuilder.DropTable(
                name: "ProductionTickets");
        }
    }
}
