using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProductionConsumption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_ProductionCompletion_CompanyId_Id",
                table: "ProductionCompletion",
                columns: new[] { "CompanyId", "Id" });

            migrationBuilder.CreateTable(
                name: "ProductionConsumption",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(16,4)", precision: 16, scale: 4, nullable: false),
                    Waste = table.Column<decimal>(type: "decimal(16,4)", precision: 16, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionConsumption", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductionConsumption_Product_CompanyId_ProductId",
                        columns: x => new { x.CompanyId, x.ProductId },
                        principalTable: "Product",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductionConsumption_ProductionCompletion_CompanyId_CompletionId",
                        columns: x => new { x.CompanyId, x.CompletionId },
                        principalTable: "ProductionCompletion",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionConsumption_CompanyId_CompletionId_ProductId",
                table: "ProductionConsumption",
                columns: new[] { "CompanyId", "CompletionId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductionConsumption_CompanyId_ProductId",
                table: "ProductionConsumption",
                columns: new[] { "CompanyId", "ProductId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductionConsumption");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ProductionCompletion_CompanyId_Id",
                table: "ProductionCompletion");
        }
    }
}
