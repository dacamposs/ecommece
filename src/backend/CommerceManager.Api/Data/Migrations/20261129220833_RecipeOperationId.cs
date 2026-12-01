using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RecipeOperationId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OperationId",
                table: "RecipeVersion",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestHash",
                table: "RecipeVersion",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecipeVersion_CompanyId_OperationId",
                table: "RecipeVersion",
                columns: new[] { "CompanyId", "OperationId" },
                unique: true,
                filter: "[OperationId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RecipeVersion_CompanyId_OperationId",
                table: "RecipeVersion");

            migrationBuilder.DropColumn(
                name: "OperationId",
                table: "RecipeVersion");

            migrationBuilder.DropColumn(
                name: "RequestHash",
                table: "RecipeVersion");
        }
    }
}
