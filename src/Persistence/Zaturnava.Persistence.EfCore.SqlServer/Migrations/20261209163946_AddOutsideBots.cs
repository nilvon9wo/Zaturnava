using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Net.NowhereAtAll.Zaturnava.Persistence.EfCore.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AddOutsideBots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Recent",
                table: "Standings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "RecentTrusted",
                table: "Standings",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "Players",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SignIns",
                table: "Players",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Players_OwnerId",
                table: "Players",
                column: "OwnerId");

            // a player known to have signed in has done so once at least; how often before, no one kept
            migrationBuilder.Sql("UPDATE Players SET SignIns = 1 WHERE LastSignedIn IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Players_OwnerId",
                table: "Players");

            migrationBuilder.DropColumn(
                name: "Recent",
                table: "Standings");

            migrationBuilder.DropColumn(
                name: "RecentTrusted",
                table: "Standings");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Players");

            migrationBuilder.DropColumn(
                name: "SignIns",
                table: "Players");
        }
    }
}
