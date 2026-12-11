using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomCharInfo.server.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261211100000_ConstantsUniquePerKind")]
    public partial class ConstantsUniquePerKind : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MovesetConstants_MovesetId_Value",
                table: "MovesetConstants");

            migrationBuilder.CreateIndex(
                name: "IX_MovesetConstants_MovesetId_Kind_Value",
                table: "MovesetConstants",
                columns: new[] { "MovesetId", "Kind", "Value" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MovesetConstants_MovesetId_Kind_Value",
                table: "MovesetConstants");

            migrationBuilder.CreateIndex(
                name: "IX_MovesetConstants_MovesetId_Value",
                table: "MovesetConstants",
                columns: new[] { "MovesetId", "Value" },
                unique: true);
        }
    }
}
