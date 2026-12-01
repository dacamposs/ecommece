using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PurchaseInstallments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "InstallmentId",
                table: "PurchasePayment",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RequestedInstallmentId",
                table: "PurchasePayment",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PurchaseInstallment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseInstallment", x => x.Id);
                    table.UniqueConstraint("AK_PurchaseInstallment_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_PurchaseInstallment_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_PurchaseInstallment_PurchaseOrder_CompanyId_OrderId",
                        columns: x => new { x.CompanyId, x.OrderId },
                        principalTable: "PurchaseOrder",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            // Preserve previously confirmed company purchases as a single installment.
            migrationBuilder.Sql(@"INSERT INTO [PurchaseInstallment] ([Id],[CompanyId],[OrderId],[Sequence],[Amount],[DueDate])
                SELECT NEWID(), o.[CompanyId], o.[Id], 1, o.[Total], o.[OrderDate]
                FROM [PurchaseOrder] o INNER JOIN [PurchaseFinanceLink] f ON f.[CompanyId]=o.[CompanyId] AND f.[OrderId]=o.[Id]
                WHERE f.[PaymentSource]=N'Company';
                UPDATE p SET [InstallmentId]=i.[Id] FROM [PurchasePayment] p INNER JOIN [PurchaseInstallment] i
                ON i.[CompanyId]=p.[CompanyId] AND i.[OrderId]=p.[OrderId] AND i.[Sequence]=1;");
            migrationBuilder.CreateIndex(
                name: "IX_PurchasePayment_CompanyId_InstallmentId",
                table: "PurchasePayment",
                columns: new[] { "CompanyId", "InstallmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInstallment_CompanyId_OrderId_Sequence",
                table: "PurchaseInstallment",
                columns: new[] { "CompanyId", "OrderId", "Sequence" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchasePayment_PurchaseInstallment_CompanyId_InstallmentId",
                table: "PurchasePayment",
                columns: new[] { "CompanyId", "InstallmentId" },
                principalTable: "PurchaseInstallment",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchasePayment_PurchaseInstallment_CompanyId_InstallmentId",
                table: "PurchasePayment");

            migrationBuilder.DropTable(
                name: "PurchaseInstallment");

            migrationBuilder.DropIndex(
                name: "IX_PurchasePayment_CompanyId_InstallmentId",
                table: "PurchasePayment");

            migrationBuilder.DropColumn(
                name: "InstallmentId",
                table: "PurchasePayment");

            migrationBuilder.DropColumn(
                name: "RequestedInstallmentId",
                table: "PurchasePayment");
        }
    }
}
