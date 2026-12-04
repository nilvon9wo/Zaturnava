using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Net.NowhereAtAll.Zaturnava.Persistence.EfCore.SqlServer.Migrations
{
    /// <summary>
    /// Every standing counted again from the games themselves, now at each fixed size of a game of several as well as
    /// at the game (the user, 2026-12-04: the small, medium and large ratings shown for people, as for bots). The
    /// standings go, and every game over is to be rated again, in the order the games ended, as the server rates them.
    /// The model is unchanged, so it leaves the model the migration before it left.
    /// </summary>
    [DbContext(typeof(GameDbContext))]
    [Migration("20261204170000_RecountStandingsBySize")]
    public partial class RecountStandingsBySize : Migration
    {
        /// <inheritdoc />
        public override IModel TargetModel => new RerateFaintBots().TargetModel;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM Standings;");
            migrationBuilder.Sql("DELETE FROM BotStandings;");
            migrationBuilder.Sql("UPDATE Games SET IsRated = 0;");
        }

        /// <summary>
        /// The standings as they were cannot come back; the games over are taken as rated again, the standings left as
        /// far as they were counted.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Games SET IsRated = 1 WHERE IsOver = 1;");
        }
    }
}
