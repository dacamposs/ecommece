using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReversalSourceIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ContributionSourceId",
                table: "FinancialReversal",
                type: "uniqueidentifier",
                nullable: true,
                computedColumnSql: "CASE WHEN [SourceType] = N'contribution' THEN [SourceId] ELSE NULL END",
                stored: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ExpenditureSourceId",
                table: "FinancialReversal",
                type: "uniqueidentifier",
                nullable: true,
                computedColumnSql: "CASE WHEN [SourceType] = N'expenditure' THEN [SourceId] ELSE NULL END",
                stored: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SettlementSourceId",
                table: "FinancialReversal",
                type: "uniqueidentifier",
                nullable: true,
                computedColumnSql: "CASE WHEN [SourceType] = N'settlement' THEN [SourceId] ELSE NULL END",
                stored: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ReimbursementSettlement_CompanyId_Id",
                table: "ReimbursementSettlement",
                columns: new[] { "CompanyId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReversal_CompanyId_ContributionSourceId",
                table: "FinancialReversal",
                columns: new[] { "CompanyId", "ContributionSourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReversal_CompanyId_ExpenditureSourceId",
                table: "FinancialReversal",
                columns: new[] { "CompanyId", "ExpenditureSourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialReversal_CompanyId_SettlementSourceId",
                table: "FinancialReversal",
                columns: new[] { "CompanyId", "SettlementSourceId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_FinancialReversal_SourceType",
                table: "FinancialReversal",
                sql: "[SourceType] IN (N'contribution', N'expenditure', N'settlement')");

            migrationBuilder.AddForeignKey(
                name: "FK_FinancialReversal_CapitalContribution_CompanyId_ContributionSourceId",
                table: "FinancialReversal",
                columns: new[] { "CompanyId", "ContributionSourceId" },
                principalTable: "CapitalContribution",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FinancialReversal_InitialExpenditure_CompanyId_ExpenditureSourceId",
                table: "FinancialReversal",
                columns: new[] { "CompanyId", "ExpenditureSourceId" },
                principalTable: "InitialExpenditure",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FinancialReversal_ReimbursementSettlement_CompanyId_SettlementSourceId",
                table: "FinancialReversal",
                columns: new[] { "CompanyId", "SettlementSourceId" },
                principalTable: "ReimbursementSettlement",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FinancialReversal_CapitalContribution_CompanyId_ContributionSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropForeignKey(
                name: "FK_FinancialReversal_InitialExpenditure_CompanyId_ExpenditureSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropForeignKey(
                name: "FK_FinancialReversal_ReimbursementSettlement_CompanyId_SettlementSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ReimbursementSettlement_CompanyId_Id",
                table: "ReimbursementSettlement");

            migrationBuilder.DropIndex(
                name: "IX_FinancialReversal_CompanyId_ContributionSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropIndex(
                name: "IX_FinancialReversal_CompanyId_ExpenditureSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropIndex(
                name: "IX_FinancialReversal_CompanyId_SettlementSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FinancialReversal_SourceType",
                table: "FinancialReversal");

            migrationBuilder.DropColumn(
                name: "ContributionSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropColumn(
                name: "ExpenditureSourceId",
                table: "FinancialReversal");

            migrationBuilder.DropColumn(
                name: "SettlementSourceId",
                table: "FinancialReversal");
        }
    }
}
