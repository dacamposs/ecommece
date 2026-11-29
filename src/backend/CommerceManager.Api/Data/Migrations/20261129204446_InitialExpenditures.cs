using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialExpenditures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InitialExpenditure",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExpenseDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    EconomicNature = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    PaymentSource = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InitialExpenditure", x => x.Id);
                    table.UniqueConstraint("AK_InitialExpenditure_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_InitialExpenditure_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_InitialExpenditure_Source", "([PaymentSource] = 'Partner' AND [PartnerId] IS NOT NULL) OR ([PaymentSource] = 'Company' AND [PartnerId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_InitialExpenditure_BusinessPartner_CompanyId_PartnerId",
                        columns: x => new { x.CompanyId, x.PartnerId },
                        principalTable: "BusinessPartner",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InitialExpenditure_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReimbursementSettlement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpenditureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReimbursementSettlement", x => x.Id);
                    table.CheckConstraint("CK_ReimbursementSettlement_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_ReimbursementSettlement_InitialExpenditure_CompanyId_ExpenditureId",
                        columns: x => new { x.CompanyId, x.ExpenditureId },
                        principalTable: "InitialExpenditure",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InitialExpenditure_CompanyId_OperationId",
                table: "InitialExpenditure",
                columns: new[] { "CompanyId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InitialExpenditure_CompanyId_PartnerId",
                table: "InitialExpenditure",
                columns: new[] { "CompanyId", "PartnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReimbursementSettlement_CompanyId_ExpenditureId",
                table: "ReimbursementSettlement",
                columns: new[] { "CompanyId", "ExpenditureId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReimbursementSettlement_CompanyId_OperationId",
                table: "ReimbursementSettlement",
                columns: new[] { "CompanyId", "OperationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReimbursementSettlement");

            migrationBuilder.DropTable(
                name: "InitialExpenditure");
        }
    }
}
