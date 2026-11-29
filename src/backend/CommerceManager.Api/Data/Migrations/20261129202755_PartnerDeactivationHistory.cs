using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PartnerDeactivationHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_BusinessPartner_CompanyId_Id",
                table: "BusinessPartner",
                columns: new[] { "CompanyId", "Id" });

            migrationBuilder.CreateTable(
                name: "PartnerDeactivation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeftAt = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerDeactivation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerDeactivation_BusinessPartner_CompanyId_PartnerId",
                        columns: x => new { x.CompanyId, x.PartnerId },
                        principalTable: "BusinessPartner",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            // Recover the currently recorded deactivation for partners already inactive.
            // Earlier cycles cleared by reactivation cannot be recovered.
            migrationBuilder.Sql(@"INSERT INTO [PartnerDeactivation] ([Id], [CompanyId], [PartnerId], [LeftAt], [Reason], [CreatedAt], [CreatedBy])
                SELECT NEWID(), [CompanyId], [Id], [LeftAt], [DeactivationReason], [UpdatedAt], N'legacy-unknown'
                FROM [BusinessPartner] WHERE [Active] = 0 AND [LeftAt] IS NOT NULL");
            migrationBuilder.CreateIndex(
                name: "IX_PartnerDeactivation_CompanyId_PartnerId_CreatedAt",
                table: "PartnerDeactivation",
                columns: new[] { "CompanyId", "PartnerId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PartnerDeactivation");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_BusinessPartner_CompanyId_Id",
                table: "BusinessPartner");
        }
    }
}
