using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PurchaseFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PurchaseFinanceLink",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenditureId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentSource = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseFinanceLink", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseFinanceLink_InitialExpenditure_CompanyId_ExpenditureId",
                        columns: x => new { x.CompanyId, x.ExpenditureId },
                        principalTable: "InitialExpenditure",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseFinanceLink_PurchaseOrder_CompanyId_OrderId",
                        columns: x => new { x.CompanyId, x.OrderId },
                        principalTable: "PurchaseOrder",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchasePayment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenditureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchasePayment", x => x.Id);
                    table.CheckConstraint("CK_PurchasePayment_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_PurchasePayment_InitialExpenditure_CompanyId_ExpenditureId",
                        columns: x => new { x.CompanyId, x.ExpenditureId },
                        principalTable: "InitialExpenditure",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePayment_PurchaseOrder_CompanyId_OrderId",
                        columns: x => new { x.CompanyId, x.OrderId },
                        principalTable: "PurchaseOrder",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseFinanceLink_CompanyId_ExpenditureId",
                table: "PurchaseFinanceLink",
                columns: new[] { "CompanyId", "ExpenditureId" },
                unique: true,
                filter: "[ExpenditureId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseFinanceLink_CompanyId_OperationId",
                table: "PurchaseFinanceLink",
                columns: new[] { "CompanyId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseFinanceLink_CompanyId_OrderId",
                table: "PurchaseFinanceLink",
                columns: new[] { "CompanyId", "OrderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePayment_CompanyId_ExpenditureId",
                table: "PurchasePayment",
                columns: new[] { "CompanyId", "ExpenditureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePayment_CompanyId_OperationId",
                table: "PurchasePayment",
                columns: new[] { "CompanyId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePayment_CompanyId_OrderId",
                table: "PurchasePayment",
                columns: new[] { "CompanyId", "OrderId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PurchaseFinanceLink");

            migrationBuilder.DropTable(
                name: "PurchasePayment");
        }
    }
}
