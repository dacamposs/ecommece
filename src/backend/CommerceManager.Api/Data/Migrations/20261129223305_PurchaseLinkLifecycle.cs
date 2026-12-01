using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PurchaseLinkLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PurchaseFinanceLink_CompanyId_ExpenditureId",
                table: "PurchaseFinanceLink");

            migrationBuilder.AddColumn<bool>(
                name: "CreatedForPurchase",
                table: "PurchaseFinanceLink",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DetachedAt",
                table: "PurchaseFinanceLink",
                type: "datetimeoffset",
                nullable: true);

            // Identify obligations created by the purchase flow and preserve links for previously cancelled orders.
            migrationBuilder.Sql(@"UPDATE l SET [CreatedForPurchase] = 1 FROM [PurchaseFinanceLink] l
                INNER JOIN [InitialExpenditure] e ON e.[CompanyId]=l.[CompanyId] AND e.[Id]=l.[ExpenditureId]
                WHERE l.[PaymentSource]=N'Partner' AND e.[OperationId]=l.[OperationId]
                AND e.[Description]=N'Compra ' + REPLACE(LOWER(CONVERT(nvarchar(36),l.[OrderId])),N'-',N'');
                UPDATE l SET [DetachedAt]=COALESCE(c.[CreatedAt],SYSDATETIMEOFFSET()) FROM [PurchaseFinanceLink] l
                INNER JOIN [PurchaseOrder] o ON o.[CompanyId]=l.[CompanyId] AND o.[Id]=l.[OrderId]
                LEFT JOIN [PurchaseCancellation] c ON c.[CompanyId]=o.[CompanyId] AND c.[OrderId]=o.[Id]
                WHERE o.[Status]=N'Cancelled';");
            migrationBuilder.CreateIndex(
                name: "IX_PurchaseFinanceLink_CompanyId_ExpenditureId",
                table: "PurchaseFinanceLink",
                columns: new[] { "CompanyId", "ExpenditureId" },
                unique: true,
                filter: "[ExpenditureId] IS NOT NULL AND [DetachedAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PurchaseFinanceLink_CompanyId_ExpenditureId",
                table: "PurchaseFinanceLink");

            migrationBuilder.DropColumn(
                name: "CreatedForPurchase",
                table: "PurchaseFinanceLink");

            migrationBuilder.DropColumn(
                name: "DetachedAt",
                table: "PurchaseFinanceLink");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseFinanceLink_CompanyId_ExpenditureId",
                table: "PurchaseFinanceLink",
                columns: new[] { "CompanyId", "ExpenditureId" },
                unique: true,
                filter: "[ExpenditureId] IS NOT NULL");
        }
    }
}
