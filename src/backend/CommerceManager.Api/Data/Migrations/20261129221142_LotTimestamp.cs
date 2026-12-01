using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CommerceManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class LotTimestamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "InventoryLot",
                type: "datetimeoffset",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));
            migrationBuilder.Sql(@"UPDATE l SET [CreatedAt] = COALESCE((SELECT MIN(m.[CreatedAt]) FROM [StockMovement] m WHERE m.[CompanyId] = l.[CompanyId] AND m.[LotId] = l.[Id]), TODATETIMEOFFSET(CONVERT(datetime2, l.[ReceivedAt]), '+00:00')) FROM [InventoryLot] l");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "InventoryLot");
        }
    }
}
