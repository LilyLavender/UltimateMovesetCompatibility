using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CustomCharInfo.server.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261205190000_AddKofiPayments")]
    public partial class AddKofiPayments : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KofiPayments",
                columns: table => new
                {
                    KofiPaymentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MessageId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    KofiTransactionId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FromName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    Currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    IsSubscription = table.Column<bool>(type: "boolean", nullable: false),
                    IsPublic = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KofiPayments", x => x.KofiPaymentId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KofiPayments_MessageId",
                table: "KofiPayments",
                column: "MessageId",
                unique: true);

            migrationBuilder.DropColumn(name: "KofiPaymentId", table: "FundingEntries");
            migrationBuilder.AddColumn<int>(
                name: "KofiPaymentId",
                table: "FundingEntries",
                type: "integer",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "KofiPaymentId", table: "FundingEntries");
            migrationBuilder.AddColumn<string>(
                name: "KofiPaymentId",
                table: "FundingEntries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.DropTable(name: "KofiPayments");
        }
    }
}
