using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PartnerInitialCapital : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartnerCreationRequest",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerCreationRequest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerCreationRequest_BusinessPartner_CompanyId_PartnerId",
                        columns: x => new { x.CompanyId, x.PartnerId },
                        principalTable: "BusinessPartner",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PartnerCreationRequest_CompanyId_OperationId",
                table: "PartnerCreationRequest",
                columns: new[] { "CompanyId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerCreationRequest_CompanyId_PartnerId",
                table: "PartnerCreationRequest",
                columns: new[] { "CompanyId", "PartnerId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PartnerCreationRequest");
        }
    }
}
