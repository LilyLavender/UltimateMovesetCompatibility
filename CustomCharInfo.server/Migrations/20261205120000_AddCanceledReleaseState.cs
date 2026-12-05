using CustomCharInfo.server.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomCharInfo.server.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261205120000_AddCanceledReleaseState")]
    public partial class AddCanceledReleaseState : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "INSERT INTO \"ReleaseStates\" (\"ReleaseStateId\", \"ReleaseStateName\") VALUES (6, 'Canceled');");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"ReleaseStates\" WHERE \"ReleaseStateId\" = 6;");
        }
    }
}
