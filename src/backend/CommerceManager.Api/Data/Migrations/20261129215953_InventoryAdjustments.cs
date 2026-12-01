using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InventoryAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "TotalCost",
                table: "StockMovement",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // Earlier versions only supported one receipt entry per lot. Preserve its recorded acquisition cost.
            migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM [StockMovement] WHERE [MovementType] <> N'PurchaseReceipt')
                THROW 51000, 'Movimentos antigos inesperados exigem revisão antes da migração.', 1;
                UPDATE m SET [TotalCost] = l.[AcquisitionCost] FROM [StockMovement] m
                INNER JOIN [InventoryLot] l ON m.[CompanyId] = l.[CompanyId] AND m.[LotId] = l.[Id]
                WHERE m.[MovementType] = N'PurchaseReceipt';");
            migrationBuilder.AlterColumn<Guid>(
                name: "ReceiptId",
                table: "InventoryLot",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "OrderLineId",
                table: "InventoryLot",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.CreateTable(
                name: "InventoryAdjustment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(16,4)", precision: 16, scale: 4, nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryAdjustment", x => x.Id);
                    table.CheckConstraint("CK_InventoryAdjustment_Quantity", "[Quantity] <> 0");
                    table.ForeignKey(
                        name: "FK_InventoryAdjustment_Product_CompanyId_ProductId",
                        columns: x => new { x.CompanyId, x.ProductId },
                        principalTable: "Product",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustment_CompanyId_OperationId",
                table: "InventoryAdjustment",
                columns: new[] { "CompanyId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustment_CompanyId_ProductId",
                table: "InventoryAdjustment",
                columns: new[] { "CompanyId", "ProductId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InventoryAdjustment");

            migrationBuilder.DropColumn(
                name: "TotalCost",
                table: "StockMovement");

            migrationBuilder.AlterColumn<Guid>(
                name: "ReceiptId",
                table: "InventoryLot",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "OrderLineId",
                table: "InventoryLot",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }
    }
}
