using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InventoryCounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryAdjustment_Quantity",
                table: "InventoryAdjustment");

            migrationBuilder.AddColumn<decimal>(
                name: "ExpectedBalance",
                table: "InventoryAdjustment",
                type: "decimal(16,4)",
                precision: 16,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PhysicalQuantity",
                table: "InventoryAdjustment",
                type: "decimal(16,4)",
                precision: 16,
                scale: 4,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryAdjustment_Quantity",
                table: "InventoryAdjustment",
                sql: "[Quantity] <> 0 OR [ExpectedBalance] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryAdjustment_Quantity",
                table: "InventoryAdjustment");

            migrationBuilder.DropColumn(
                name: "ExpectedBalance",
                table: "InventoryAdjustment");

            migrationBuilder.DropColumn(
                name: "PhysicalQuantity",
                table: "InventoryAdjustment");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryAdjustment_Quantity",
                table: "InventoryAdjustment",
                sql: "[Quantity] <> 0");
        }
    }
}
