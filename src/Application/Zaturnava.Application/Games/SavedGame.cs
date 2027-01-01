using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// A game as it stood when last saved, at its record's version: its state (<see cref="GameStateJson"/>) and its log as
/// told so far, with the face-off a person may call then, if any, each as JSON; so that the host reads a game, never
/// replays it (the user, 2027-01-01: "Never assume that reconstructing game state from historical moves is an
/// acceptable way to access game information"). Reading one costs under a millisecond; replaying a game, as long as
/// the game is. Good only for a record at <paramref name="Version"/>: a record carried on to a later version (a move
/// made) carries the old saved game with it, which then says nothing of it.
/// </summary>
public sealed record SavedGame(int Version, string State, string Told)
{
    /// <summary>The game <paramref name="snapshot"/> is, saved: its state, and its log told to date.</summary>
    public static SavedGame Of([Required] GameSnapshot snapshot) =>
        new(
            snapshot.Record.Version,
            GameStateJson.Write(snapshot.State),
            JsonSerializer.Serialize(
                new SavedLog(
                    GameTelling.Told(snapshot.Rules, snapshot.Told, snapshot.Events),
                    snapshot.FaceOffOpening
                )
            )
        );

    /// <summary>The state saved.</summary>
    public GameState StateRead() => GameStateJson.Read(this.State);

    /// <summary>The log saved, and the face-off a person may call.</summary>
    public SavedLog LogRead() =>
        JsonSerializer.Deserialize<SavedLog>(this.Told) ?? throw new JsonException("A game's log was saved as null.");
}

/// <summary>A game's log as told so far, and the face-off a person may call then, if any.</summary>
public sealed record SavedLog(ToldLog Log, FaceOffOpening? Opening);
