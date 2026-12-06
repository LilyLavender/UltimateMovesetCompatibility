using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomCharInfo.server.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261205210000_AddDionysusSupport")]
    public partial class AddDionysusSupport : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DionysusMode",
                table: "Movesets",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "DionysusSlotCount",
                table: "Movesets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Edition",
                table: "MovesetHooks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "SlotHookUnderDionysus",
                table: "MovesetHooks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Edition",
                table: "MovesetArticles",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "DionysusMode", table: "Movesets");
            migrationBuilder.DropColumn(name: "DionysusSlotCount", table: "Movesets");
            migrationBuilder.DropColumn(name: "Edition", table: "MovesetHooks");
            migrationBuilder.DropColumn(name: "SlotHookUnderDionysus", table: "MovesetHooks");
            migrationBuilder.DropColumn(name: "Edition", table: "MovesetArticles");
        }
    }
}
