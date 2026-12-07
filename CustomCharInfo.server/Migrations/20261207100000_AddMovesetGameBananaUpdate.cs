using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomCharInfo.server.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261207100000_AddMovesetGameBananaUpdate")]
    public partial class AddMovesetGameBananaUpdate : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "GameBananaUpdatedAt",
                table: "Movesets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GameBananaCheckedAt",
                table: "Movesets",
                type: "timestamp with time zone",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "GameBananaUpdatedAt", table: "Movesets");
            migrationBuilder.DropColumn(name: "GameBananaCheckedAt", table: "Movesets");
        }
    }
}
