using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Net.NowhereAtAll.Zaturnava.Persistence.EfCore.SqlServer.Migrations
{
    /// <summary>
    /// The Tafl and Checkers pieces' take without moving, an action named <c>execute</c> till now, is <c>capture</c>
    /// (the user, 2026-12-24: "we are taking captives, not killing them"; and a migration rather than the old name
    /// still read: "Either performing a data migration or just scrapping the games seem more pragmatic"). The games
    /// kept are renamed with it, so that they replay. The model is unchanged, so it leaves the model the migration
    /// before it left.
    /// </summary>
    [DbContext(typeof(GameDbContext))]
    [Migration("20261224200000_RenameExecuteToCapture")]
    public partial class RenameExecuteToCapture : Migration
    {
        /// <inheritdoc />
        public override IModel TargetModel => new AddBotConduct().TargetModel;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE ActionEntity SET Kind = 'capture' WHERE Kind = 'execute';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE ActionEntity SET Kind = 'execute' WHERE Kind = 'capture';");
        }
    }
}
