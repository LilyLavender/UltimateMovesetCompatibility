using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CustomCharInfo.server.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261205180000_AddFunding")]
    public partial class AddFunding : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FundingSettings",
                columns: table => new
                {
                    FundingSettingsId = table.Column<int>(type: "integer", nullable: false),
                    StartMonth = table.Column<DateOnly>(type: "date", nullable: true),
                    KofiUrl = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FundingSettings", x => x.FundingSettingsId);
                });

            migrationBuilder.CreateTable(
                name: "FundingMonthlyCosts",
                columns: table => new
                {
                    FundingMonthlyCostId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EffectiveMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    AmountUsd = table.Column<decimal>(type: "numeric(10,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FundingMonthlyCosts", x => x.FundingMonthlyCostId);
                });

            migrationBuilder.CreateTable(
                name: "FundingEntries",
                columns: table => new
                {
                    FundingEntryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReceivedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    AmountUsd = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    Note = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Source = table.Column<int>(type: "integer", nullable: false),
                    KofiPaymentId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FundingEntries", x => x.FundingEntryId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FundingMonthlyCosts_EffectiveMonth",
                table: "FundingMonthlyCosts",
                column: "EffectiveMonth",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FundingEntries");
            migrationBuilder.DropTable(name: "FundingMonthlyCosts");
            migrationBuilder.DropTable(name: "FundingSettings");
        }
    }
}
