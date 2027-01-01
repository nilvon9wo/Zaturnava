using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Reports;
using Net.NowhereAtAll.Zaturnava.Persistence.EfCore.Entities;

namespace Net.NowhereAtAll.Zaturnava.Persistence.EfCore;

public sealed class GameDbContext(DbContextOptions<GameDbContext> options) : DbContext(options)
{
    // a player's id is a GUID's 32 hex digits; a token's hash, SHA-256's 64
    private const int IdLength = 32;
    private const int TokenHashLength = 64;
    private const int ProviderLength = 40;
    private const int LoginKeyLength = 200;
    private const int GameIdLength = 64;
    private const int BotIdLength = 64;

    // seats and actions are reached only through their game
    public DbSet<GameEntity> Games => this.Set<GameEntity>();

    // each game as it stood when last saved: kept apart from the games, so that listing them never reads it
    public DbSet<SavedGameEntity> SavedGames => this.Set<SavedGameEntity>();

    // what is said at each table: kept apart from the games, as talk changes nothing in play
    public DbSet<ChatEntity> Chats => this.Set<ChatEntity>();

    // the players who have signed in; their logins are reached only through them
    public DbSet<PlayerEntity> Players => this.Set<PlayerEntity>();

    public DbSet<SessionEntity> Sessions => this.Set<SessionEntity>();

    // where each player stands at each game: let go with the player
    public DbSet<StandingEntity> Standings => this.Set<StandingEntity>();

    // where each of the server's bots stands at each game
    public DbSet<BotStandingEntity> BotStandings => this.Set<BotStandingEntity>();

    // how the server's bots have done against each other, in the games played to rate them
    public DbSet<BotMatchupEntity> BotMatchups => this.Set<BotMatchupEntity>();

    // what players have reported may be going wrong, each with the game as it stood
    public DbSet<BugReportEntity> BugReports => this.Set<BugReportEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        _ = modelBuilder.Entity<BugReportEntity>(MapBugReport);
        _ = modelBuilder.Entity<BotMatchupEntity>(MapBotMatchup);
        _ = modelBuilder.Entity<GameEntity>(MapGame);
        _ = modelBuilder.Entity<SavedGameEntity>(MapSavedGame);
        _ = modelBuilder.Entity<SeatEntity>(MapSeat);
        _ = modelBuilder.Entity<ActionEntity>(MapAction);
        _ = modelBuilder.Entity<ChatEntity>(MapChat);
        _ = modelBuilder.Entity<PlayerEntity>(MapPlayer);
        _ = modelBuilder.Entity<LoginEntity>(MapLogin);
        _ = modelBuilder.Entity<SessionEntity>(MapSession);
        _ = modelBuilder.Entity<StandingEntity>(MapStanding);
        _ = modelBuilder.Entity<BotStandingEntity>(MapBotStanding);
    }

    private static void MapBugReport(EntityTypeBuilder<BugReportEntity> report)
    {
        _ = report.HasKey(entity => entity.Id);
        _ = report.Property(entity => entity.Id).HasMaxLength(IdLength);
        _ = report.Property(entity => entity.ReporterId).HasMaxLength(IdLength);
        _ = report.Property(entity => entity.GameId).HasMaxLength(GameIdLength);
        _ = report.Property(entity => entity.RulesetId).HasMaxLength(GameIdLength);
        _ = report.Property(entity => entity.Description).HasMaxLength(BugReportService.MaximumLength);
        // reports are read the earliest first, and looked up by game
        _ = report.HasIndex(entity => entity.At);
        _ = report.HasIndex(entity => entity.GameId);
    }

    private static void MapBotMatchup(EntityTypeBuilder<BotMatchupEntity> matchup)
    {
        _ = matchup.HasKey(entity => new { entity.Ruleset, entity.First, entity.Second });
        _ = matchup.Property(entity => entity.Ruleset).HasMaxLength(GameIdLength);
        _ = matchup.Property(entity => entity.First).HasMaxLength(BotIdLength);
        _ = matchup.Property(entity => entity.Second).HasMaxLength(BotIdLength);
    }

    private static void MapBotStanding(EntityTypeBuilder<BotStandingEntity> standing)
    {
        _ = standing.HasKey(entity => new { entity.BotId, entity.Game });
        _ = standing.Property(entity => entity.BotId).HasMaxLength(BotIdLength);
        _ = standing.Property(entity => entity.Game).HasMaxLength(GameIdLength);
        // a leaderboard lists one game's bots, most games won first
        _ = standing.HasIndex(entity => new { entity.Game, entity.Won });
    }

    private static void MapStanding(EntityTypeBuilder<StandingEntity> standing)
    {
        _ = standing.HasKey(entity => new { entity.PlayerId, entity.Game });
        _ = standing.Property(entity => entity.PlayerId).HasMaxLength(IdLength);
        _ = standing.Property(entity => entity.Game).HasMaxLength(GameIdLength);
        _ = standing.HasOne<PlayerEntity>().WithMany().HasForeignKey(entity => entity.PlayerId);
        // a leaderboard lists one game's players, highest rated first
        _ = standing.HasIndex(entity => new { entity.Game, entity.Elo });
    }

    private static void MapPlayer(EntityTypeBuilder<PlayerEntity> player)
    {
        _ = player.HasKey(entity => entity.Id);
        _ = player.Property(entity => entity.Id).HasMaxLength(IdLength);
        _ = player.Property(entity => entity.Name).HasMaxLength(PlayerService.MaximumNameLength);
        _ = player.Property(entity => entity.Description).HasMaxLength(PlayerService.MaximumDescriptionLength);
        _ = player.HasMany(entity => entity.Logins).WithOne().HasForeignKey(login => login.PlayerId);
        // an outside bot is its owner's: their bots are listed for them
        _ = player.Property(entity => entity.OwnerId).HasMaxLength(IdLength);
        _ = player.HasIndex(entity => entity.OwnerId);
    }

    private static void MapLogin(EntityTypeBuilder<LoginEntity> login)
    {
        _ = login.HasKey(entity => new { entity.Provider, entity.Key });
        _ = login.Property(entity => entity.Provider).HasMaxLength(ProviderLength);
        _ = login.Property(entity => entity.Key).HasMaxLength(LoginKeyLength);
    }

    private static void MapSession(EntityTypeBuilder<SessionEntity> session)
    {
        _ = session.HasKey(entity => entity.TokenHash);
        _ = session.Property(entity => entity.TokenHash).HasMaxLength(TokenHashLength);
        _ = session.HasOne<PlayerEntity>().WithMany().HasForeignKey(entity => entity.PlayerId);
    }

    private static void MapGame(EntityTypeBuilder<GameEntity> game)
    {
        _ = game.HasKey(entity => entity.Id);
        _ = game.Property(entity => entity.Version).IsConcurrencyToken();
        // a lobby lists the games newest change first
        _ = game.HasIndex(entity => entity.LastChanged);
        _ = game.HasMany(entity => entity.Seats).WithOne().HasForeignKey(seat => seat.GameId);
        _ = game.HasMany(entity => entity.Actions).WithOne().HasForeignKey(action => action.GameId);
    }

    private static void MapSavedGame(EntityTypeBuilder<SavedGameEntity> saved)
    {
        _ = saved.HasKey(entity => entity.GameId);
        _ = saved.Property(entity => entity.GameId).HasMaxLength(GameIdLength);
    }

    private static void MapSeat(EntityTypeBuilder<SeatEntity> seat)
    {
        _ = seat.HasKey(entity => entity.Id);
        _ = seat.HasIndex(entity => new { entity.GameId, entity.Seat }).IsUnique();
    }

    private static void MapAction(EntityTypeBuilder<ActionEntity> action)
    {
        _ = action.HasKey(entity => entity.Id);
        _ = action.HasIndex(entity => new { entity.GameId, entity.Sequence }).IsUnique();
    }

    private static void MapChat(EntityTypeBuilder<ChatEntity> chat)
    {
        _ = chat.HasKey(entity => entity.Id);
        _ = chat.HasIndex(entity => new { entity.TableId, entity.Number }).IsUnique();
    }
}
