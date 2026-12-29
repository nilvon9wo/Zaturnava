using System.Collections.Immutable;
using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Presentation;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class TableTest : IDisposable
{
    private static readonly Seating SeatZero = new(FakeGameServer.GameId, new SeatClaim(0, FakeGameServer.Token));
    private static readonly Seating SeatOne = new(FakeGameServer.GameId, new SeatClaim(1, FakeGameServer.Token));

    private static readonly EventDto Rolled = new(0, EventDto.Rolled, 1, "Yellow rolled 2 (Horse).", null, null);
    private static readonly EventDto Moved = new(1, EventDto.Moved, 1, "Yellow's Horse moved.", 2, 3);
    private static readonly EventDto Captured =
        new(2, EventDto.Captured, 1, "Yellow took Black's Pawn (+1).", null, null);

    /// <summary>Splitting text into its words, however spaced.</summary>
    private const StringSplitOptions Words = StringSplitOptions.RemoveEmptyEntries;

    private readonly PageContext _page = new();

    public void Dispose() => this._page.Dispose();

    [Fact]
    public void Render_WhenTheGameEndedWithAPaidBot_WarnsThatPlayingAgainCostsTokens()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = null,
            Outcome = new OutcomeDto([0], "one-team-left", "only one team has pieces left"),
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                1,
                FakeGameServer.SeatZeroToMove.Seats[1] with { Bot = "Claude", BotId = "claude", IsPaidBot = true }
            ),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("button.again.paid").Click();

        // Assert
        Assert.Equal(
            ("Play again, with Claude: costs tokens", 0, "claude", FakeGameServer.GameId),
            (
                table.Find("button.again").TextContent.Trim(),
                table.FindAll("button.again.primary").Count,
                this._page.Server.Created?.Bots[1],
                this._page.Server.Created?.Continuing
            )
        );
    }

    [Fact]
    public void Render_WhenItIsThePlayersTurn_ShowsTheBoardAndWhatTheyMayDo()
    {
        // Arrange - nothing beyond seat 0 to move

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (4, "Raja", "Your move.", "Black You 0", "Pass", "turn yours", true),
            (
                table.FindAll("rect.cell").Count,
                table.Find("svg.board .piece title").TextContent,
                table.Find("p.status").TextContent,
                Text(table.FindAll("li.seat")[0]),
                table.Find("button.action").TextContent.Trim(),
                table.Find("div.turn").ClassName,
                table.Find("svg.board .piece").ClassList.Contains("movable")
            )
        );
    }

    [Theory]
    [InlineData(null, "Black's Raja")]
    [InlineData("Leader", "Black's Raja, Leader")]
    public void Render_WhenACellHoldsAPiece_NamesItOnHoverOverTheCell(string? pieceClass, string expected)
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Class = pieceClass }],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal((expected, 0), (Cell(table, 0).TextContent, Cell(table, 1).ChildElementCount));
    }

    [Fact]
    public void Click_WhenOnAPieceThePlayerMayNotMove_TellsOfItBesideTheBoard()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [.. FakeGameServer.SeatZeroToMove.Pieces, new PieceDto(9, "elephant", "Elephant", 1, 3)],
            Kinds =
            [
                new PieceKindDto("elephant", "Elephant", 5)
                {
                    Moves = ["Any distance orthogonally"],
                    Captures = ["Any distance orthogonally"],
                    Powers = ["Tramples Elephants."],
                    SpecialPowers = ["Trumpets."],
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 3).Click();

        // Assert
        Assert.Equal(
            ("Elephant", "Owner Yellow Square c3 Value 5", "Moves Captures Common powers Special powers",
                "Tramples Elephants. Trumpets.", 0),
            (
                table.Find(".piece-card h2").TextContent,
                Facts(table),
                string.Join(" ", table.FindAll(".piece-card h3").Select(heading => heading.TextContent)),
                $"{table.Find(".piece-card ul.powers li").TextContent} "
                    + table.Find(".piece-card ul.special-powers li").TextContent,
                table.FindAll("svg.board .cell.selected").Count
            )
        );
    }

    [Fact]
    public void Click_WhenTheChessSetIsShown_TellsOfThePieceByItsNames()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Class = "Leader",
                    Restrictions = ["Never beside another Raja."],
                    Weaknesses = ["One colour of square"],
                },
            ],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(
            parameters => parameters.Add(x => x.Seating, SeatZero).Add(x => x.Pieces, PieceSet.Chess)
        );

        // Act
        Cell(table, 0).Click();

        // Assert - the rules' restrictions apart from the move's own weaknesses (the user's distinction of 2026-11-19)
        Assert.Equal(
            (
                "King",
                "Owner Black Square c0 Class Leader Value 5",
                "Never beside another King.",
                "One colour of square"
            ),
            (
                table.Find(".piece-card h2").TextContent,
                Facts(table),
                table.Find(".piece-card ul.restrictions li").TextContent,
                table.Find(".piece-card ul.weaknesses li").TextContent
            )
        );
    }

    [Fact]
    public void Click_WhenTheKindIsDrawn_DrawsItsMovesAroundThePieceInsteadOfWords()
    {
        // Arrange - on a 3 x 3 diagram, the Raja on cell 4 moves up to 7 and captures on 6 and 7
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Moves = ["One cell straight forward"],
                    Diagram = new MoveDiagramDto(3, [7], [6, 7], []),
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("square dark", "square light move", "square light", 1, 0, "forward moves", "true"),
            (
                Square(table, 6).ClassName,
                Square(table, 7).ClassName,
                Square(table, 1).ClassName,
                Square(table, 4).QuerySelectorAll(".piece-icon").Length,
                table.FindAll(".piece-card ul.moves").Count,
                string.Join(" ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim())),
                table.Find(".diagram-toggles .show-moves").GetAttribute("aria-pressed")
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerAsksForTheKindsCaptures_DrawsThemInsteadOfItsMoves()
    {
        // Arrange - on a 3 x 3 diagram, the Raja on cell 4 moves up to 7 and captures on 6 and 7
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        table.Find(".diagram-toggles .show-captures").Click();

        // Assert
        Assert.Equal(
            ("square dark capture", "square light capture", "forward captures", "true", "false"),
            (
                Square(table, 6).ClassName,
                Square(table, 7).ClassName,
                string.Join(" ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim())),
                table.Find(".diagram-toggles .show-captures").GetAttribute("aria-pressed"),
                table.Find(".diagram-toggles .show-moves").GetAttribute("aria-pressed")
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerLastLookedAtACardsCaptures_OpensTheNextOnItsCapturesAndRemembersMoves()
    {
        // Arrange - the browser remembers captures (the user's word of 2026-11-20: the cards no longer remembered)
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.card-captures").SetResult("shown");
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();
        string opened = table.Find(".diagram-toggles .show-captures").GetAttribute("aria-pressed")!;
        table.Find(".diagram-toggles .show-moves").Click();

        // Assert
        Assert.Equal(
            ("true", true),
            (
                opened,
                this._page.JSInterop.Invocations["zaturnava.save"]
                    .Any(saved => saved.Arguments.SequenceEqual(["zaturnava.card-captures", "hidden"]))
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerAsksForTheKindsMovesAgain_DrawsThemInsteadOfItsCaptures()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-captures").Click();

        // Act
        table.Find(".diagram-toggles .show-moves").Click();

        // Assert
        Assert.Equal(("square dark", "square light move"), (Square(table, 6).ClassName, Square(table, 7).ClassName));
    }

    [Fact]
    public void Click_WhenTheKindOnlyLeapsAndMovesAlikeForwardAndBack_ShowsNoForwardNorPlainMoveInTheKey()
    {
        // Arrange - on a 5 x 5 diagram, the piece on 12 leaps two squares along each row and column, as a War Engine
        // does, and captures nothing it does not move to
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(5, [2, 10, 14, 22], [], []) { Leaps = [2, 10, 14, 22] },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("leaps there, over anything between", 0, 0),
            (
                string.Join(" | ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim())),
                table.FindAll(".move-diagram-turn .forward-arrow").Count,
                table.FindAll(".diagram-toggles").Count
            )
        );
    }

    [Theory]
    [InlineData(1, "--side: 3; --column: 1; --row: 1; --across: 0; --down: -1", "Play another move")]
    [InlineData(2, "--side: 3; --column: 1; --row: 1; --across: 0; --down: 1", "Play another move")]
    [InlineData(3, "--side: 3; --column: 1; --row: 1; --across: 0; --down: -1", "Play another move")]
    public void Click_WhenThePlayerPlaysAMove_MovesThePieceFromItsSquareToTheNextItMayMoveTo(
        int plays,
        string expected,
        string button
    )
    {
        // Arrange - on a 3 x 3 diagram, the Raja on cell 4 moves up to 7 or down to 1 (playtest 2026-11-15, C3)
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7, 1], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        string? before = table.Find(".diagram-play .play-example").GetAttribute("aria-label");

        // Act
        for (int play = 0; play < plays; play++)
        {
            table.Find(".diagram-play .play-example").Click();
        }

        // Assert
        Assert.Equal(
            ("Play move", expected, button, 0, 0),
            (
                before,
                table.Find(".move-diagram .example-piece").GetAttribute("style"),
                table.Find(".diagram-play .play-example").GetAttribute("aria-label"),
                Square(table, 4).QuerySelectorAll(".piece-icon").Length,
                table.FindAll(".move-diagram .example-taken").Count
            )
        );
    }

    [Theory]
    [InlineData(
        3,
        "6",
        "",
        "",
        "--side: 3; --column: 0; --row: 0; --across: 1; --down: 1",
        "--side: 3; --column: 1; --row: 1; --across: -1; --down: -1"
    )]
    [InlineData(
        5,
        "",
        "22",
        "",
        "--side: 5; --column: 2; --row: 1; --across: 0; --down: 1",
        "--side: 5; --column: 2; --row: 2; --across: 0; --down: -2"
    )]
    [InlineData(
        5,
        "",
        "",
        "17,22,7",
        "--side: 5; --column: 2; --row: 0; --across: 0; --down: 2",
        "--side: 5; --column: 2; --row: 2; --across: 0; --down: -1"
    )]
    public void Click_WhenThePlayerPlaysACapture_MovesThePieceAndTakesTheEnemy(
        int side,
        string captures,
        string jumps,
        string custody,
        string taken,
        string moving
    )
    {
        // Arrange - the Raja on the centre takes: on 6 of a 3 x 3 diagram; or, on a 5 x 5, by jumping from 12 to 22
        // over the enemy on 17; or by moving to 17, holding the enemy on 22 with the piece of its side on 7
        static int[] Cells(string text) =>
            text.Length == 0 ? [] : [.. text.Split(',').Select(cell => int.Parse(cell, CultureInfo.InvariantCulture))];
        int[] held = Cells(custody);
        MoveDiagramDto diagram = new(side, [1], [.. Cells(captures)], [])
        {
            Jumps = [.. Cells(jumps)],
            Custody = held.Length == 0 ? null : new CustodyDto(held[0], held[1], held[2]),
        };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = diagram }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-captures").Click();

        // Act
        table.Find(".diagram-play .play-example").Click();

        // Assert
        Assert.Equal(
            (taken, moving),
            (
                table.Find(".move-diagram .example-taken").GetAttribute("style"),
                table.Find(".move-diagram .example-piece").GetAttribute("style")
            )
        );
    }

    [Theory]
    [InlineData(false, "square move", "square move")]
    [InlineData(true, "square", "square")]
    public void Click_WhenACaptureIsPlayed_RingsOnlyTheEnemyTakenAndDotsTheSquaresItCouldStillMoveTo(
        bool isObstructed,
        string up,
        string upFar
    )
    {
        // Arrange - on 5 x 5, a slider on 12 moves and captures left to 11, up to 17 and 22, and right to 13 and 14;
        // perhaps a piece put in its way on 17, cutting off 22 (the user's word of 2026-11-20: the Dragon Horse's
        // capture ringed squares it could only move to; the same for every piece)
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(5, [11, 13, 14, 17, 22], [11, 13, 14, 17, 22], [])
                    {
                        CaptureObstacles = [17],
                        CaptureObstructed = [22],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-captures").Click();
        table.Find(".diagram-options .show-obstacles").Change(isObstructed);

        // Act - the second capture, on 13
        table.Find(".diagram-play .play-example").Click();
        table.Find(".diagram-play .play-example").Click();

        // Assert - 13 ringed; 14, behind it, neither; 11 a move; 17 and 22 moves, unless in the way or cut off
        Assert.Equal(
            ("square capture", "square", "square move", up, upFar),
            (
                ClassesOf(Square(table, 13)),
                ClassesOf(Square(table, 14)),
                ClassesOf(Square(table, 11)),
                ClassesOf(Square(table, 17)),
                ClassesOf(Square(table, 22))
            )
        );

        static string ClassesOf(AngleSharp.Dom.IElement square) =>
            string.Join(' ', square.ClassList.Where(name => name is "square" or "capture" or "move"));
    }

    [Fact]
    public void Click_WhenThePlayerSwitchesWhatIsDrawn_StopsTheExamplePlaying()
    {
        // Arrange - a move played
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-play .play-example").Click();

        // Act
        table.Find(".diagram-toggles .show-captures").Click();

        // Assert
        Assert.Equal(
            (0, 1, "Play capture"),
            (
                table.FindAll(".move-diagram .example-piece").Count,
                Square(table, 4).QuerySelectorAll(".piece-icon").Length,
                table.Find(".diagram-play .play-example").GetAttribute("aria-label")
            )
        );
    }

    [Fact]
    public void Click_WhenPiecesAreInTheWay_PlaysOnlyMovesStillReached()
    {
        // Arrange - the Raja on 4 slides up to 7 or down to 1, a piece put on 7, in its way
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7, 1], [], []) { Obstacles = [7] },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-options .show-obstacles").Change(true);

        // Act
        table.Find(".diagram-play .play-example").Click();

        // Assert
        Assert.Equal(
            "--side: 3; --column: 1; --row: 1; --across: 0; --down: 1",
            table.Find(".move-diagram .example-piece").GetAttribute("style")
        );
    }

    [Fact]
    public void Click_WhenAnotherPiecesCardWithNothingToPlayReplacesOne_PlaysNothing()
    {
        // Arrange - the Raja's move played; Yellow's piece on cell 1 neither moves nor captures
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [new PieceDto(0, "raja", "Raja", 0, 0), new PieceDto(1, "stone", "Stone", 1, 1)],
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [], []) },
                new PieceKindDto("stone", "Stone", 1) { Diagram = new MoveDiagramDto(3, [], [], []) },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-play .play-example").Click();

        // Act
        Cell(table, 1).Click();

        // Assert
        Assert.Equal(
            ("Stone", 0, 1),
            (
                table.Find(".piece-card h2").TextContent,
                table.FindAll(".move-diagram .example-piece").Count,
                Square(table, 4).QuerySelectorAll(".piece-icon").Length
            )
        );
    }

    [Fact]
    public void Click_WhenTheKindTakesByCustodyAndItsCapturesAreAskedFor_DrawsOneWithThePartnerBeyondTheEnemy()
    {
        // Arrange - on a 7 x 7 diagram, the piece on 24 slides forward; it moves to 31, next to the enemy on 38,
        // which its partner on 45 holds with it
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(7, [31, 38, 45], [], []) { Custody = new CustodyDto(31, 38, 45) },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        table.Find(".diagram-toggles .show-captures").Click();

        // Assert
        Assert.Equal(
            (
                "square light move",
                "square dark taken capture",
                "square light partner",
                "forward | moves here | an enemy, taken | a piece of its side, holding the enemy with it"
            ),
            (
                Square(table, 31).ClassName,
                Square(table, 38).ClassName,
                Square(table, 45).ClassName,
                string.Join(" | ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim()))
            )
        );
    }

    [Theory]
    [InlineData(0, "--own: var(--seat-0); --foe: var(--seat-1); --ally: var(--seat-2)")]
    [InlineData(1, "--own: var(--seat-1); --foe: var(--seat-2); --ally: var(--seat-3)")]
    public void Click_WhenAPiecesCardIsDrawn_ColoursItsSideItsEnemiesAndItsAllyBySeat(int owner, string colours)
    {
        // Arrange - the user's report of 2026-11-19: captures were drawn red whoever captured; Black and Green take
        // Yellow, Yellow and Red take Green
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [new PieceDto(0, "raja", "Raja", owner, 0)],
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ($"--side: 3; {colours}", colours),
            (
                table.Find(".move-diagram").GetAttribute("style"),
                table.Find(".diagram-key").GetAttribute("style")
            )
        );
    }

    [Theory]
    [InlineData("show-moves", "true", "false", "square light move")]
    [InlineData("show-captures", "false", "true", "square dark capture")]
    public void Click_WhenAPowerIsDrawnAndThePlayerAsksForMovesOrCaptures_LeavesThePowerForThem(
        string asked,
        string isMoving,
        string isCapturing,
        string expected
    )
    {
        // Arrange - the user's report of 2026-11-19: a Western Pawn's first move shown, its moves and captures were
        // gone; on a 3 x 3 diagram, it moves to 7, captures on 6, and its first move lands two ahead
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [6], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto(
                                "First move",
                                new MoveDiagramDto(3, [], [], [])
                                {
                                    Told = "Two ahead.",
                                    Example = new PlayedExampleDto(7, []),
                                }
                            ),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-power").Click();
        string pressedOnPower =
            $"{table.Find(".show-moves").GetAttribute("aria-pressed")},"
            + $"{table.Find(".show-captures").GetAttribute("aria-pressed")}";

        // Act
        table.Find($".diagram-toggles .{asked}").Click();

        // Assert
        Assert.Equal(
            ("false,false", isMoving, isCapturing, "false", expected),
            (
                pressedOnPower,
                table.Find(".show-moves").GetAttribute("aria-pressed"),
                table.Find(".show-captures").GetAttribute("aria-pressed"),
                table.Find(".show-power").GetAttribute("aria-pressed"),
                Square(table, asked == "show-moves" ? 7 : 6).ClassName
            )
        );
    }

    [Fact]
    public void Click_WhenAKindOnlyCapturesAndHasAPower_OffersItsCapturesAndThePowerAlone()
    {
        // Arrange - on a 3 x 3 diagram, it captures on 7 alone, and has a power
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [], [7], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto("Escape", new MoveDiagramDto(3, [], [], []) { Told = "Off." }),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("Captures:true | Escape:false", "square light capture"),
            (
                string.Join(
                    " | ",
                    table.FindAll(".diagram-toggles button")
                        .Select(button => $"{button.TextContent}:{button.GetAttribute("aria-pressed")}")
                ),
                Square(table, 7).ClassName
            )
        );
    }

    [Fact]
    public void Click_WhenAPowerAnswersAnEnemysMove_PlaysTheEnemysMoveFirstThenTakesIt()
    {
        // Arrange - en passant, on a 3 x 3 diagram: the enemy goes from 8 to 2, past the piece; it lands on 5, taking
        // it, and, as no power yet does, another on 0, there all along
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto(
                                "En passant",
                                new MoveDiagramDto(3, [], [], [])
                                {
                                    Told = "En passant.",
                                    Marks = [new CellMarkDto("taken capture", "the enemy, taken", [2])],
                                    Example = new PlayedExampleDto(5, [2, 0]) { EnemyFrom = 8 },
                                }
                            ),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-power").Click();

        // Act
        table.Find(".play-example").Click();

        // Assert - the enemy drawn where it came from, moving to where it is taken
        Assert.Equal(
            (
                "move-diagram playing",
                "example-taken led,example-taken",
                "--column: 2; --row: 0; --across: 0; --down: 2",
                "example-piece after-lead"
            ),
            (
                table.Find(".move-diagram").ClassName,
                string.Join(",", table.FindAll(".move-diagram .example-taken").Select(taken => taken.ClassName)),
                table.Find(".move-diagram .example-taken").GetAttribute("style")?.Split("; ", 2)[1],
                table.Find(".move-diagram .example-piece").ClassName
            )
        );
    }

    [Fact]
    public void Click_WhenAPowerIsAChainOfJumps_PlaysEachJumpItsEnemyGoneInTurn()
    {
        // Arrange - a chain, on a 3 x 3 diagram: from 4 it lands on 8, taking 5... then on 2, taking 7 (the user's
        // report of 2026-11-19: the Checkers pieces drew no chain)
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto(
                                "Chain of jumps",
                                new MoveDiagramDto(3, [], [], [])
                                {
                                    Told = "Jumps on.",
                                    Example = new PlayedExampleDto(2, [5, 7]) { Via = 8 },
                                }
                            ),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-power").Click();

        // Act
        table.Find(".play-example").Click();

        // Assert - the piece landing first a square right and up, then going on; the enemies gone in turn
        Assert.Equal(
            (
                "example-piece chain",
                "--via-across: 1; --via-down: -1",
                "example-taken jumped-first,example-taken jumped-last"
            ),
            (
                table.Find(".move-diagram .example-piece").ClassName,
                table.Find(".move-diagram .example-piece").GetAttribute("style")?.Split("; ", 6)[5],
                string.Join(",", table.FindAll(".move-diagram .example-taken").Select(taken => taken.ClassName))
            )
        );
    }

    [Fact]
    public void Click_WhenAPowerMovesAnotherOfItsOwnSide_PlaysThatPieceJumpingTooItsMarkHidden()
    {
        // Arrange - castling, on a 3 x 3 diagram: the piece on 4 goes to 0, its Rook on 2 jumping to 1 (the user's
        // report of 2026-11-19: the castling drawn showed no Rook moving)
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto(
                                "Castling",
                                new MoveDiagramDto(3, [], [], [])
                                {
                                    Told = "Castles.",
                                    Marks =
                                    [
                                        new CellMarkDto("partner", "its own Rook", [2]),
                                        new CellMarkDto("unattacked", "no enemy may capture here", [0, 1]),
                                    ],
                                    Example = new PlayedExampleDto(0, []) { PartnerFrom = 2, PartnerTo = 1 },
                                }
                            ),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-power").Click();

        // Act
        table.Find(".play-example").Click();

        // Assert - the Rook drawn where it stands, jumping one square to its left; its mark there hidden meanwhile
        Assert.Equal(
            ("--column: 2; --row: 2; --across: -1; --down: 0", true, 1),
            (
                table.Find(".move-diagram .example-partner").GetAttribute("style")?.Split("; ", 2)[1],
                table.Find(".move-diagram [data-cell='2']").ClassList.Contains("left"),
                table.FindAll(".move-diagram .left").Count
            )
        );
    }

    [Fact]
    public void Click_WhenAPowerSwapsWithAnAllysPiece_DrawsThatPieceInTheAllysColourGoingWhereItWas()
    {
        // Arrange - a swap, on a 3 x 3 diagram: the piece on 4 goes to 1, the ally's piece on 1 coming to 4 (the
        // user's report 30802921, #773: "It looks like a black piece capturing another black piece rather than
        // swapping with a green piece")
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto(
                                "Swap",
                                new MoveDiagramDto(3, [], [], [])
                                {
                                    Told = "Swaps.",
                                    Marks = [new CellMarkDto("partner ally", "an ally's piece", [1])],
                                    Example = new PlayedExampleDto(1, []) { PartnerFrom = 1, PartnerTo = 4 },
                                }
                            ),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-power").Click();

        // Act
        table.Find(".play-example").Click();

        // Assert - drawn as an ally's, Black's ally Green's colour given
        string? colours = table.Find(".diagram-key").GetAttribute("style");
        Assert.Equal(
            (true, true),
            (
                table.Find(".move-diagram .example-partner").ClassList.Contains("ally"),
                colours?.Contains("--ally: var(--seat-2)", StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void Click_WhenAPowerTakesAPieceOfItsOwnSide_DrawsAndPlaysItInItsOwnColour()
    {
        // Arrange - gone berserk, on a 3 x 3 diagram: an enemy on its throne, 1; landing on 7, it takes its own 8
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto(
                                "Berserk",
                                new MoveDiagramDto(3, [], [], [])
                                {
                                    Told = "Berserk.",
                                    Marks =
                                    [
                                        new CellMarkDto("partner foe on-throne", "an enemy on its throne", [1]),
                                        new CellMarkDto("taken capture friend", "its own, taken", [8]),
                                    ],
                                    Example = new PlayedExampleDto(7, [8]),
                                }
                            ),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-power").Click();

        // Act
        table.Find(".play-example").Click();

        // Assert
        Assert.Equal(
            ("square light partner foe on-throne", "square dark taken capture friend", "example-taken friend"),
            (
                Square(table, 1).ClassName,
                Square(table, 8).ClassName,
                table.Find(".move-diagram .example-taken").ClassName
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerAsksForPiecesInTheWayOfItsCaptures_PutsThemThereAndFadesWhatTheyStop()
    {
        // Arrange - on a 3 x 3 diagram, it captures on 6 and 7; a piece on 7 would stop its capture on 6
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [1], [6, 7], [])
                    {
                        CaptureObstacles = [7],
                        CaptureObstructed = [6],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-toggles .show-captures").Click();

        // Act
        table.Find(".diagram-options .show-obstacles").Change(true);

        // Assert - with no capture left unstopped, none to play
        Assert.Equal(
            ("square light obstacle", "square dark obstructed capture", "no longer captured on", 0),
            (
                Square(table, 7).ClassName,
                Square(table, 6).ClassName,
                table.FindAll(".diagram-key .key-item")[^1].TextContent,
                table.FindAll(".play-example").Count
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerAsksToSeeTheKindAcrossARiver_DrawsItSteppingSidewaysToo()
    {
        // Arrange - on a 3 x 3 diagram, on its own side forward to 7; across a river, to 3 and 5 too
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [7], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto("Across a river", new MoveDiagramDto(3, [3, 5, 7], [3, 5, 7], [])),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        string before = Square(table, 3).ClassName!;

        // Act - where it stands changes how it moves: checked, not chosen (the user's report of 2026-11-19)
        table.Find(".diagram-options .show-situation").Change(true);

        // Assert
        Assert.Equal(
            ("square light", "square light move", true, "Across a river", "square light capture"),
            (
                before,
                Square(table, 3).ClassName,
                table.Find(".diagram-options .show-situation").HasAttribute("checked"),
                table.Find(".diagram-options label").TextContent.Trim(),
                CapturesOn(table, 3)
            )
        );

        static string? CapturesOn(IRenderedComponent<Table> table, int cell)
        {
            table.Find(".diagram-toggles .show-captures").Click();
            return Square(table, cell).ClassName;
        }
    }

    [Fact]
    public void Change_WhenThePlayerUnchecksWhereItStands_DrawsItAsBefore()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Alternates =
                        [
                            new NamedDiagramDto("Across a river", new MoveDiagramDto(3, [3, 5, 7], [], [])),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-options .show-situation").Change(true);

        // Act
        table.Find(".diagram-options .show-situation").Change(false);

        // Assert
        Assert.Equal(
            ("square light", false),
            (Square(table, 3).ClassName, table.Find(".diagram-options .show-situation").HasAttribute("checked"))
        );
    }

    [Fact]
    public void Click_WhenThePlayerAsksForAPowerAtWork_MarksItsCellsTellsItAndPlaysIt()
    {
        // Arrange - on a 3 x 3 diagram, a power drawn: a trail on 7, an enemy taken on 5, landing on 8
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Elsewhere = new MoveDiagramDto(3, [1, 7], [], []),
                        RiverRow = 2,
                        Alternates =
                        [
                            new NamedDiagramDto(
                                "En passant",
                                new MoveDiagramDto(3, [], [], [])
                                {
                                    Told = "It takes in passing.",
                                    Marks =
                                    [
                                        new CellMarkDto("trail", "where it came from", [7]),
                                        new CellMarkDto("taken capture", "taken", [5]),
                                        new CellMarkDto("move", "it lands here", [8]),
                                    ],
                                    Example = new PlayedExampleDto(8, [5]),
                                }
                            ),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        table.Find(".diagram-toggles .show-power").Click();
        table.Find(".play-example").Click();

        // Assert - what changes its moves, not shown with a power
        Assert.Equal(
            (
                "square light trail",
                "square light taken capture",
                "Play it",
                1,
                "It takes in passing. | forward | where it came from | taken | it lands here",
                0
            ),
            (
                Square(table, 7).ClassName,
                Square(table, 5).ClassName,
                table.Find(".play-example").GetAttribute("aria-label"),
                table.FindAll(".move-diagram .example-taken").Count,
                string.Join(" | ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim())),
                table.FindAll(".diagram-options").Count
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerTurnsBackFromAPowerToItsMoves_DrawsThemAsCheckedBefore()
    {
        // Arrange - its river unchecked, then a power chosen
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Elsewhere = new MoveDiagramDto(3, [1, 7], [], []),
                        RiverRow = 2,
                        Alternates =
                        [
                            new NamedDiagramDto("Escape", new MoveDiagramDto(3, [], [], []) { Told = "Off." }),
                        ],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-options .show-terrain").Change(false);
        table.Find(".diagram-toggles .show-power").Click();
        int playsOnPower = table.FindAll(".play-example").Count;

        // Act
        table.Find(".diagram-toggles .show-moves").Click();

        // Assert - on an open board still, the power let go; nothing to play of a power with no example
        Assert.Equal(
            (0, false, "false", "true", "square light move"),
            (
                playsOnPower,
                table.Find(".diagram-options .show-terrain").HasAttribute("checked"),
                table.Find(".diagram-toggles .show-power").GetAttribute("aria-pressed"),
                table.Find(".diagram-toggles .show-moves").GetAttribute("aria-pressed"),
                Square(table, 1).ClassName
            )
        );
    }

    [Fact]
    public void Click_WhenThePieceIsAMercenary_LabelsItSoWithALinkToTheRules()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5) { IsMercenary = true, Drawbacks = ["Berserk, now and then."] },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert - among its drawbacks, as is going berserk
        Assert.Equal(
            ("Mercenary", DocsLinks.Mercenaries, 2),
            (
                table.Find("ul.drawbacks li.mercenary a").TextContent,
                table.Find("ul.drawbacks li.mercenary a").GetAttribute("href"),
                table.FindAll("ul.drawbacks li").Count
            )
        );
    }

    [Fact]
    public void Render_WhenAPieceIsAMercenaryThoughItsKindIsNot_MarksItAndSaysSo()
    {
        // Arrange - a mercenary promoted into a kind that is none, as a Shogi Pawn into a Western Rook (the user's
        // report of 2026-11-20: whether it stays a mercenary could not be seen)
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces = [view.Pieces[0] with { IsMercenary = true }, .. view.Pieces.Skip(1)],
            Kinds = [new PieceKindDto("raja", "Raja", 5)],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        int coins = table.FindAll("circle.mercenary-coin").Count;

        // Act
        Cell(table, 0).Click();

        // Assert - a gold coin on the board; on its card, among its drawbacks
        Assert.Equal((1, 1), (coins, table.FindAll("ul.drawbacks li.mercenary").Count));
    }

    [Fact]
    public void Render_WhenAPieceHasRestrictionsBoughtOff_BadgesEachAndListsThemOnItsCard()
    {
        // Arrange - both its restrictions bought off (specification §8)
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces = [view.Pieces[0] with { Lifted = ["movement", "area"] }, .. view.Pieces.Skip(1)],
            Kinds = [new PieceKindDto("raja", "Raja", 5)],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        string badges = string.Join(",", table.FindAll("rect.lift-badge").Select(badge => badge.ClassName));

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            (
                "lift-badge lift-movement,lift-badge lift-area",
                "Its limit on how it moves|Its limit on where it goes"
            ),
            (badges, string.Join("|", table.FindAll("ul.lifted li").Select(line => line.TextContent)))
        );
    }

    [Fact]
    public void Click_WhenAPieceHasLiftsDrawn_DrawsThemUntilThePlayerTurnsThemOffAndRemembersThat()
    {
        // Arrange - on a 3 x 3 diagram, the Raja on cell 4 moves up to 7; its lifts let it move down to 1 instead
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces =
            [
                view.Pieces[0] with
                {
                    Lifted = ["movement"],
                    LiftedDiagram = new MoveDiagramDto(3, [1], [1], []),
                },
                .. view.Pieces.Skip(1),
            ],
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        string? lifted = Square(table, 1).ClassName;

        // Act
        table.Find(".show-lifts input").Change(false);

        // Assert
        Assert.Equal(
            ("square light move", "square light move", true),
            (
                lifted,
                Square(table, 7).ClassName,
                this._page.JSInterop.Invocations["zaturnava.save"]
                    .Any(saved => saved.Arguments.SequenceEqual(["zaturnava.card-lifts", "hidden"]))
            )
        );
    }

    [Fact]
    public void Click_WhenAPieceHasLifts_OffersThemAmongTheDrawingsOptionsAfterItsButtons()
    {
        // Arrange - the user's report 4ecb617e (#725): "It is confusing that the 'With lifts' checkbox appears before
        // the buttons on the cards instead of after them"
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces =
            [
                view.Pieces[0] with { LiftedDiagram = new MoveDiagramDto(3, [1], [1], []) },
                .. view.Pieces.Skip(1),
            ],
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert - the buttons, then the options, the lifts among them
        Assert.Equal(
            "diagram-toggles,diagram-options",
            string.Join(
                ',',
                table.FindAll(".piece-card .diagram-toggles, .piece-card .diagram-options:has(.show-lifts)")
                    .Select(group => group.ClassName)
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerLastTurnedCardLiftsOff_DrawsHowItsKindMoves()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.card-lifts").SetResult("hidden");
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces =
            [
                view.Pieces[0] with { LiftedDiagram = new MoveDiagramDto(3, [1], [1], []) },
                .. view.Pieces.Skip(1),
            ],
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [6, 7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();
        string? opened = Square(table, 7).ClassName;
        table.Find(".show-lifts input").Change(true);

        // Assert - opened without; then with, once asked
        Assert.Equal(("square light move", "square light move"), (opened, Square(table, 1).ClassName));
    }

    [Fact]
    public void Click_WhenThePieceMayGoBerserkButIsNoMercenary_ListsThatDrawbackAlone()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Drawbacks = ["Berserk, now and then."] }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("Berserk, now and then.", 0),
            (table.Find("ul.drawbacks li").TextContent, table.FindAll("ul.drawbacks li.mercenary").Count)
        );
    }

    [Fact]
    public void Render_WhenAPalaceOnlyHoldsTheKind_DrawsItsWallsWithoutLines()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [1, 7], [], [])
                    {
                        Palace = [0, 1, 2, 3, 4, 5, 6, 7, 8],
                        IsPalaceLined = false,
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            (0, "its palace, which confines it but in rare cases"),
            (
                table.FindAll(".move-diagram .palace-line").Count,
                table.FindAll(".diagram-key .key-item")[^1].TextContent
            )
        );
    }

    [Theory]
    [InlineData(true, "By a river")]
    [InlineData(false, "In a palace")]
    public void Click_WhenThePlayerPutsTheRiverOrPalaceAway_DrawsTheKindOnAnOpenBoard(bool isRiver, string label)
    {
        // Arrange - on a 3 x 3 diagram, a river just ahead of the Raja, or a palace about it, where it stands; on an
        // open board, it moves to 1 and 7 alike, forward and back
        MoveDiagramDto open = new(3, [1, 7], [], []);
        MoveDiagramDto held = isRiver
            ? new MoveDiagramDto(3, [1], [], []) { RiverRow = 2, Elsewhere = open }
            : new MoveDiagramDto(3, [1, 7], [], []) { Palace = [0, 1, 2, 3, 4, 5, 6, 7, 8], Elsewhere = open };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces =
            [
                .. FakeGameServer.SeatZeroToMove.Pieces.Select(piece =>
                    piece.Cell == 0 && !isRiver ? piece with { Diagram = held } : piece
                ),
            ],
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = held }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        (string Label, bool IsChecked) before = (
            table.Find(".diagram-options label").TextContent.Trim(),
            table.Find(".diagram-options .show-terrain").HasAttribute("checked")
        );

        // Act
        table.Find(".diagram-options .show-terrain").Change(false);

        // Assert
        Assert.Equal(
            ((label, true), false, "square light move", 0, "moves"),
            (
                before,
                table.Find(".diagram-options .show-terrain").HasAttribute("checked"),
                Square(table, 7).ClassName,
                table.FindAll(".move-diagram .palace-lines").Count,
                string.Join(" | ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim()))
            )
        );
    }

    [Fact]
    public void Change_WhenThePlayerChoosesWhereThePalacesThroneIs_DrawsItSoFromAListNotBoxes()
    {
        // Arrange - the user's report of 2026-12-21, c75b217b: "you are using the checkboxes like radio buttons... in
        // the center isn't represented"; on a 3 x 3 diagram, in the centre it moves to 7; with its throne in a corner,
        // to 8, a palace about it; the piece on a board, out of any palace, so its palace unchecked at first
        MoveDiagramDto corner = new(3, [8], [], []) { Palace = [4, 5, 7, 8], Throne = 4 };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Palace = [0, 1, 2, 3, 4, 5, 6, 7, 8],
                        Elsewhere = new MoveDiagramDto(3, [1, 7], [], []),
                        Alternates = [new NamedDiagramDto("Throne in a corner", corner)],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        (bool IsChecked, int Lists, string Open) before = (
            table.Find(".diagram-options .show-terrain").HasAttribute("checked"),
            table.FindAll(".diagram-options .throne-at").Count,
            Square(table, 1).ClassName!
        );
        table.Find(".diagram-options .show-terrain").Change(true);

        // Act
        table.Find(".diagram-options .throne-at").Change("Throne in a corner");

        // Assert - the palace's places listed, none a box; no arrow, as it moves alike forward and back
        Assert.Equal(
            (
                (false, 0, "square light move"),
                "in the centre|in a corner",
                0,
                "square dark move",
                0
            ),
            (
                before,
                string.Join('|', table.FindAll(".throne-at option").Select(option => option.TextContent.Trim())),
                table.FindAll(".diagram-options .show-situation").Count,
                Square(table, 8).ClassName,
                table.FindAll(".forward-arrow").Count
            )
        );
    }

    [Fact]
    public void Change_WhenThePlayerChoosesTheThroneInTheCentreAgain_DrawsItAsAtFirst()
    {
        // Arrange
        MoveDiagramDto corner = new(3, [8], [], []) { Palace = [4, 5, 7, 8], Throne = 4 };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [7], [], [])
                    {
                        Palace = [0, 1, 2, 3, 4, 5, 6, 7, 8],
                        Alternates = [new NamedDiagramDto("Corner", corner)],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-options .throne-at").Change("Corner");
        string? cornered = Square(table, 8).ClassName;

        // Act
        table.Find(".diagram-options .throne-at").Change(string.Empty);

        // Assert - a name not of the form "Throne ..." listed as it is
        Assert.Equal(
            ("square dark move", "square dark", "Corner"),
            (cornered, Square(table, 8).ClassName, table.FindAll(".throne-at option")[1].TextContent.Trim())
        );
    }

    [Fact]
    public void Click_WhenTheArmyMovesRightAndTheBoardIsTurned_TurnsTheDiagramAsTheBoardShowsIt()
    {
        // Arrange - Black's pieces move right, so its own view turns the board for forward to point up; the board is
        // then turned a quarter clockwise, so forward points right on screen
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                0,
                FakeGameServer.SeatZeroToMove.Seats[0] with { Forward = new DirectionDto(1, 0) }
            ),
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [7], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("button.turn-right").Click();

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("transform: rotate(90deg)", "transform: rotate(-90deg)", "forward moves"),
            (
                table.Find(".move-diagram-turn").GetAttribute("style"),
                table.Find(".move-diagram .upright").GetAttribute("style"),
                string.Join(" ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim()))
            )
        );
    }

    [Fact]
    public void Click_WhenThePieceStandsOnALightSquare_DrawsItOnALightSquareAmongDarkOnes()
    {
        // Arrange - Yellow's Elephant on c1, a light square
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [.. FakeGameServer.SeatZeroToMove.Pieces, new PieceDto(9, "elephant", "Elephant", 1, 1)],
            Kinds = [new PieceKindDto("elephant", "Elephant", 4) { Diagram = new MoveDiagramDto(3, [], [], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 1).Click();

        // Assert
        Assert.Equal(
            ("square light", "square dark", "square light"),
            (Square(table, 4).ClassName, Square(table, 1).ClassName, Square(table, 0).ClassName)
        );
    }

    [Fact]
    public void Click_WhenTheKindHopsOverAPieceDrawn_SaysWhatThatPieceIsAndTellsItsMovesInWordsToo()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Captures = ["Hops over the first piece"],
                    Diagram = new MoveDiagramDto(3, [], [], [7]),
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            (
                "square light screen",
                "a piece to hop over: next to it, or further along its line",
                "Hops over the first piece"
            ),
            (
                Square(table, 7).ClassName,
                table.FindAll(".diagram-key .key-item")[^1].TextContent,
                table.Find(".piece-card ul.captures li").TextContent
            )
        );
    }

    [Fact]
    public void Click_WhenTheKindJumps_MarksWhereItLandsAndTellsItsJumpsInWordsToo()
    {
        // Arrange - on a 3 x 3 diagram, the Raja takes the piece on 7, just ahead, and lands on... 7 standing for the
        // square beyond, as the diagram is small: it lands on 6
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Captures = ["Jumps over a piece, and on"],
                    Diagram = new MoveDiagramDto(3, [], [7], []) { Jumps = [6] },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            (
                "square dark jump",
                "lands here, empty, having jumped and taken the piece before it; and may jump on again",
                "Jumps over a piece, and on"
            ),
            (
                Square(table, 6).ClassName,
                table.FindAll(".diagram-key .key-item")[^1].TextContent,
                table.Find(".piece-card ul.captures li").TextContent
            )
        );
    }

    [Fact]
    public void Click_WhenTheKindStepsAlongPalaceLines_DrawsThePalaceAboutItWithItsLinesToTheThrone()
    {
        // Arrange - on a 5 x 5 diagram, the Raja on 12, the throne of a palace from 6 to 18
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(5, [6, 7, 8], [6, 7, 8], [])
                    {
                        Palace = [6, 7, 8, 11, 12, 13, 16, 17, 18],
                    },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        AngleSharp.Dom.IElement wall = table.Find(".move-diagram .palace-lines rect");
        AngleSharp.Dom.IElement line = table.FindAll(".move-diagram .palace-lines line")[0];
        Assert.Equal(
            (
                "1 1 3 3",
                8,
                "1.5 3.5 2.5 2.5",
                "in a palace, standing on its throne: along each line to the throne it moves and captures, "
                    + "diagonally too"
            ),
            (
                string.Join(' ', ((string[])["x", "y", "width", "height"]).Select(wall.GetAttribute)),
                table.FindAll(".move-diagram .palace-lines line").Count,
                string.Join(' ', ((string[])["x1", "y1", "x2", "y2"]).Select(line.GetAttribute)),
                table.FindAll(".diagram-key .key-item")[^1].TextContent
            )
        );
    }

    [Fact]
    public void Click_WhenThePieceIsDrawnWhereItStandsInItsPalace_DrawsThatWithItsLinesToTheThroneWhereItIs()
    {
        // Arrange - the piece on the board's cell 0 drawn on a 5 x 5 diagram, on 12, in a palace from 6 to 18 whose
        // throne is 6, behind it and to its left; its kind drawn on a 3 x 3 diagram
        MoveDiagramDto standing = new(5, [6, 7], [6, 7], [])
        {
            Palace = [6, 7, 8, 11, 12, 13, 16, 17, 18],
            Throne = 6,
        };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces =
            [
                .. FakeGameServer.SeatZeroToMove.Pieces.Select(piece =>
                    piece.Cell == 0 ? piece with { Diagram = standing } : piece
                ),
            ],
            Kinds = [new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [7], [], []) }],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        AngleSharp.Dom.IElement line = table.FindAll(".move-diagram .palace-lines line")[0];
        Assert.Equal(
            (
                25,
                8,
                "1.5 3.5",
                "its palace, as it stands in it: along each line drawn through its square, it moves and captures; "
                    + "diagonally, only where such a line runs so"
            ),
            (
                table.FindAll(".move-diagram .square").Count,
                table.FindAll(".move-diagram .palace-lines line").Count,
                $"{line.GetAttribute("x2")} {line.GetAttribute("y2")}",
                table.FindAll(".diagram-key .key-item")[^1].TextContent
            )
        );
    }

    [Fact]
    public void Click_WhenARiverHoldsTheKindBack_DrawsTheRiverAlongTheFirstRowAcrossIt()
    {
        // Arrange - on a 3 x 3 diagram, a river just ahead of the Raja, under the top row
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5) { Diagram = new MoveDiagramDto(3, [1], [1], []) { RiverRow = 2 } },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("square light river-bank", "square dark", "a river it may not cross", 0),
            (
                Square(table, 7).ClassName,
                Square(table, 4).ClassName,
                table.FindAll(".diagram-key .key-item")[^1].TextContent,
                table.FindAll(".piece-card ul.moves").Count
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerAsksForPiecesInTheWay_PutsThemThereAndFadesWhatTheyStopItReaching()
    {
        // Arrange - on a 3 x 3 diagram, a piece on 7, just ahead of the Raja, would stop it reaching 6
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [1, 6, 7], [], []) { Obstacles = [7], Obstructed = [6] },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        string before = Square(table, 7).ClassName!;

        // Act
        table.Find(".diagram-options .show-obstacles").Change(true);

        // Assert
        Assert.Equal(
            (
                "square light move",
                "square light obstacle",
                "square dark move obstructed",
                "a piece in its way | no longer reached",
                true
            ),
            (
                before,
                Square(table, 7).ClassName,
                Square(table, 6).ClassName,
                string.Join(" | ", table.FindAll(".diagram-key .key-item").Skip(2).Select(item => item.TextContent)),
                table.Find(".diagram-options .show-obstacles").HasAttribute("checked")
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerTakesThePiecesInTheWayAwayAgain_DrawsItsMovesUnstopped()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(3, [1, 6, 7], [], []) { Obstacles = [7], Obstructed = [6] },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        table.Find(".diagram-options .show-obstacles").Change(true);

        // Act
        table.Find(".diagram-options .show-obstacles").Change(false);

        // Assert
        Assert.Equal(
            ("square light move", "square dark move"),
            (Square(table, 7).ClassName, Square(table, 6).ClassName)
        );
    }

    [Fact]
    public void Click_WhenTheKindLeapsToASquare_RingsItAndSaysItLeapsThereAndSlidesElsewhere()
    {
        // Arrange - on a 5 x 5 diagram, the Raja on 12 moves to 17, next ahead, slides on to 22, and leaps to 21
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(5, [17, 21, 22], [], []) { Leaps = [21] },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            (
                "square light move leap",
                "square dark move",
                "forward | moves | leaps there, over anything between | any other dot farther off: slides there, up to "
                    + "the first piece in the way"
            ),
            (
                Square(table, 21).ClassName,
                Square(table, 22).ClassName,
                string.Join(" | ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim()))
            )
        );
    }

    [Fact]
    public void Click_WhenTheKindLeapsAndOnlyStepsOtherwise_SaysNothingOfSliding()
    {
        // Arrange - on a 5 x 5 diagram, the Raja on 12 steps to 17 and leaps to 21
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Diagram = new MoveDiagramDto(5, [17, 21], [], []) { Leaps = [21] },
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            "forward | moves | leaps there, over anything between",
            string.Join(" | ", table.FindAll(".diagram-key .key-item").Select(item => item.TextContent.Trim()))
        );
    }

    [Fact]
    public void Click_WhenTheKindIsNotDrawn_TellsItsMovesInWords()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    Moves = ["One cell in any direction"],
                    Diagram = new MoveDiagramDto(0, [], [], []),
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("One cell in any direction", 0),
            (table.Find(".piece-card ul.moves li").TextContent, table.FindAll(".move-diagram").Count)
        );
    }

    [Theory]
    [InlineData(false, null, "Promotes to Queen, Rook (not yet in play)")]
    [InlineData(true, "on the last row", "Promotes to Queen, Rook, on the last row")]
    public void Click_WhenTheKindHasAPromotionOfItsOwn_TellsWhatItMayBecomeWhereAndWhetherItIsPlayed(
        bool isPlayed,
        string? where,
        string expected
    )
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Kinds =
            [
                new PieceKindDto("raja", "Raja", 5)
                {
                    PromotesTo = ["Queen", "Rook"],
                    IsPromotionPlayed = isPlayed,
                    PromotesWhere = where,
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.EndsWith(expected, string.Join(" ", Facts(table).Split((char[]?)null, Words)), StringComparison.Ordinal);
    }

    [Fact]
    public void Click_WhenOnAnEmptyCellAfterAPiece_KeepsTellingOfThePiece()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        Cell(table, 2).Click();

        // Assert
        Assert.Equal(("Raja", "Owner Black Square c0"), (table.Find(".piece-card h2").TextContent, Facts(table)));
    }

    [Fact]
    public void PutAway_WhenThePieceCardIsClosed_TellsOfNoPiece()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        table.Find(".piece-card button.close").Click();

        // Assert
        Assert.Empty(table.FindAll(".piece-card"));
    }

    [Fact]
    public void Render_WhenACellIsAThrone_OutlinesItInItsSeatsColour()
    {
        // Arrange - nothing beyond the board, whose cell 1 is seat 1's throne

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal("throne seat-1", table.Find("rect.throne").GetAttribute("class"));
    }

    [Fact]
    public void Render_WhenTheBoardHasARiver_DrawsItWavingWithNoWordsForIt()
    {
        // Arrange - a river between the first two cells, up the board, a cell long: four bends
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Lines = [new LineDto("river", 0.5, -0.5, 0.5, 0.5)],
            Terrain = "A river runs north to south.",
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        AngleSharp.Dom.IElement line = table.Find("path.line");
        Assert.Equal(
            (
                "line river",
                "M0.5 0.5Q0.62 0.375 0.5 0.25Q0.38 0.125 0.5 0Q0.62 -0.125 0.5 -0.25Q0.38 -0.375 0.5 -0.5",
                false
            ),
            (
                line.GetAttribute("class"),
                line.GetAttribute("d"),
                table.Markup.Contains("A river runs", StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void Render_WhenTheBoardHasAPalace_DrawsItsWallBattlementedOutward()
    {
        // Arrange - the wall along the bottom of the first cell, left to right: two gaps and two merlons, which stand
        // out below it, outside the palace
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Lines = [new LineDto("palace", -0.5, -0.5, 0.5, -0.5)],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        AngleSharp.Dom.IElement line = table.Find("path.line");
        Assert.Equal(
            (
                "line palace",
                "M-0.5 0.5L-0.5 0.5L-0.25 0.5L-0.25 0.58L0 0.58L0 0.5L0.25 0.5L0.25 0.58L0.5 0.58L0.5 0.5"
            ),
            (line.GetAttribute("class"), line.GetAttribute("d"))
        );
    }

    [Fact]
    public void Render_WhenTheBoardHasALineOfAnotherKind_DrawsItStraight()
    {
        // Arrange - a line along the top of the first cell
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Lines = [new LineDto("wall", -0.5, 1, 0.5, 1)],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal("M-0.5 -1L0.5 -1", table.Find("path.line.wall").GetAttribute("d"));
    }

    [Fact]
    public void Render_WhenTheBoardHasNoTerrain_DrawsNoLines()
    {
        // Arrange - nothing beyond the board

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Empty(table.FindAll("path.line"));
    }

    [Theory]
    [InlineData(true, false, "Pick a ringed piece, then a marked square.")]
    [InlineData(false, true, "Choose what to do:")]
    [InlineData(true, true, "Move a ringed piece (pick it, then a marked square), or:")]
    public void Render_WhenItIsThePlayersTurn_SaysHowToTakeIt(bool hasMoves, bool hasOthers, string expected)
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            LegalActions =
            [
                .. hasMoves ? new[] { FakeGameServer.Forward } : [],
                .. hasOthers ? new[] { FakeGameServer.Pass } : [],
            ],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(expected, table.Find("p.hint").TextContent);
    }

    [Fact]
    public void Click_WhenAPieceIsPickedUp_MarksWhereItCanGo()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            ("selected", true, false, true, "mark|mark", "piece seat-0 movable picked"),
            (
                Cell(table, 0).ClassList.Contains("selected") ? "selected" : "not selected",
                Cell(table, 1).ClassList.Contains("target"),
                Cell(table, 2).ClassList.Contains("target"),
                Cell(table, 3).ClassList.Contains("target"),
                string.Join("|", table.FindAll("circle.mark").Select(mark => mark.GetAttribute("class"))),
                table.Find("svg.board .piece").GetAttribute("class")
            )
        );
    }

    [Theory]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 1)]
    public void Click_WhenThePiecePickedUpCouldTakeAPieceOfTheTeam_OffersItOnlyWithTheSafetyOff(
        bool isSafetyOn,
        bool isOffered,
        int warnings
    )
    {
        // Arrange - Green's Pawn, Black's ally, on cell 1; Yellow's on cell 3
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces = [.. view.Pieces, new PieceDto(1, "pawn", "Pawn", 2, 1), new PieceDto(2, "pawn", "Pawn", 1, 3)],
            Seats = [.. view.Seats, new SeatDto(2, "Green", 0, 0, "bot", "Midas", [])],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.IsSafetyOn, isSafetyOn)
        );

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            (isOffered, true, warnings),
            (
                Cell(table, 1).ClassList.Contains("target"),
                Cell(table, 3).ClassList.Contains("target"),
                table.FindAll("p.safety-off").Count
            )
        );
    }

    [Fact]
    public void Click_WhenThePiecePickedUpMayEscapeTheBoard_AsksAsAPromotionIsTheEscapeTheCallToAction()
    {
        // Arrange - the piece on cell 0 may escape off the board, as a Tafl King on its far corner may (the user's
        // reports of 2026-11-19: nothing to click to escape; then, staying plain and the escape plain to see)
        ActionDto flee = FleeAt(0);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [flee] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();
        string shown = $"{table.Find(".flight .hint").TextContent}|{table.Find(".flight button.later").TextContent}";

        // Act
        table.Find(".flight button.flee").Click();

        // Assert
        Assert.Equal(
            ("Black's Raja on c0 may escape the board, or stay:|Stay on the board", flee, 0),
            (shown, this._page.Server.Submitted?.Action, table.FindAll("button.at-cell").Count)
        );
    }

    [Fact]
    public void Click_WhenThePiecePickedUpMayDoWhatNeitherPromotesNorEscapes_OffersItAsAPlainButton()
    {
        // Arrange - an action of a kind the page knows nothing of, taken at the piece on cell 0
        ActionDto other = FleeAt(0) with { Kind = "anoint", Label = "Anoint it" };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [other] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        table.Find("button.at-cell").Click();

        // Assert
        Assert.Equal((other, 0), (this._page.Server.Submitted?.Action, table.FindAll(".flight").Count));
    }

    [Fact]
    public void Click_WhenTheEscapeIsPutOff_PutsThePieceDownAsItWas()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [FleeAt(0)] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        table.Find(".flight button.later").Click();

        // Assert
        Assert.Equal((0, null), (table.FindAll(".flight").Count, this._page.Server.Submitted));
    }

    [Fact]
    public void Render_WhenThePieceArrivedWhereItMayEscapeAsTheTurnWouldEnd_PicksItUpToAskAtOnce()
    {
        // Arrange - the game waits on whether it leaves, or stays and the turn ends
        ActionDto stay = FleeAt(0) with
        {
            Kind = "pass",
            Arguments = ImmutableSortedDictionary.CreateRange(
                StringComparer.Ordinal,
                [KeyValuePair.Create("actor", "0")]
            ),
            Label = "Stay on the board",
        };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [stay, FleeAt(0)], Fleeing = 0 };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find(".flight button.later").Click();

        // Assert
        Assert.Equal(stay, this._page.Server.Submitted?.Action);
    }

    [Theory]
    [InlineData(true, 0, 24.2, "⏸ 25 s", "Your General faces an enemy leader")]
    [InlineData(true, 1, 3.0, "⏸ 3 s", "'s General faces an enemy leader: the game waits")]
    [InlineData(false, 0, 3.0, "⏸ 3 s", "'s General faces an enemy leader: the game waits")]
    [InlineData(true, 1, null, null, null)]
    [InlineData(true, null, null, null, null)]
    public void Render_WhenTheGameIsPausedForAFaceOff_TellsEveryPlayerAndWatcherWhyAndHowLong(
        bool isSeated,
        int? seat,
        double? left,
        string? seconds,
        string? why
    )
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { PausedFor = seat, PauseLeft = left };

        // Act
        IRenderedComponent<Table> table = this.Render(isSeated ? SeatZero : Seating.Watching(FakeGameServer.GameId));

        // Assert
        string? shownWhy = table.FindAll("p.face-off-paused .pause-why").SingleOrDefault()?.TextContent;
        Assert.Equal(
            (seconds, true),
            (
                table.FindAll("p.face-off-paused .pause-left").SingleOrDefault()?.TextContent,
                why is null ? shownWhy is null : shownWhy?.Contains(why, StringComparison.Ordinal) is true
            )
        );
    }

    private static ActionDto FleeAt(int cell) =>
        new(
            "flee",
            ImmutableSortedDictionary.CreateRange(
                StringComparer.Ordinal,
                [KeyValuePair.Create("actor", "0"), KeyValuePair.Create("cell", $"{cell}")]
            )
        )
        {
            Label = "Escape off the board",
        };

    [Fact]
    public void Click_WhenThePiecePickedUpMaySwapWithAnAllysPiece_OffersItWithTheSafetyOn()
    {
        // Arrange - Green's Pawn, Black's ally, on cell 1, the move onto it a swap (the user's report of 2026-11-19:
        // with the safety on, no swap was offered)
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces = [.. view.Pieces, new PieceDto(1, "pawn", "Pawn", 2, 1)],
            Seats = [.. view.Seats, new SeatDto(2, "Green", 0, 0, "bot", "Midas", [])],
            LegalActions =
            [
                .. view.LegalActions.Select(action =>
                    action.Arguments.GetValueOrDefault("to") == "1"
                        ? action with { Label = "Swap places with Green's Pawn" }
                        : action
                ),
            ],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.IsSafetyOn, true)
        );

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.True(Cell(table, 1).ClassList.Contains("target"));
    }

    [Theory]
    [InlineData(false, 0, 2, "true")]
    [InlineData(false, 1, 2, null)]
    [InlineData(true, -1, 0, null)]
    public void Click_WhenAMoveOntoAnAllyMaySwapOrCapture_AsksWhichWithTheSafetyOffAndSubmitsTheAnswer(
        bool isSafetyOn,
        int answer,
        int asked,
        string? captures
    )
    {
        // Arrange - Green's Pawn, Black's ally, on cell 1: the move onto it a swap, or a capture of it (the user's
        // request of 2026-11-19: with Safety off, ask "Swap or capture?")
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        ActionDto swap = view.LegalActions.First(action => action.Arguments.GetValueOrDefault("to") == "1") with
        {
            Label = "Swap places with Green's Pawn",
        };
        ActionDto capture = swap with { Arguments = swap.Arguments.Add("captures", "true"), Label = null };
        this._page.Server.View = view with
        {
            Pieces = [.. view.Pieces, new PieceDto(1, "pawn", "Pawn", 2, 1)],
            Seats = [.. view.Seats, new SeatDto(2, "Green", 0, 0, "bot", "Midas", [])],
            LegalActions =
            [
                .. view.LegalActions.Where(action => action.Arguments.GetValueOrDefault("to") != "1"),
                swap,
                capture,
            ],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.IsSafetyOn, isSafetyOn)
        );
        Cell(table, 0).Click();

        // Act
        Cell(table, 1).Click();
        int shown = table.FindAll(".either-of button").Count;
        // the swap green, the capture red (the user, 2026-11-20), by their classes
        string labels = string.Join(
            "|",
            table.FindAll(".either-of .swap, .either-of .capture").Select(button => button.TextContent.Trim())
        );
        if (answer >= 0)
        {
            table.Find(answer == 0 ? ".either-of button.capture" : ".either-of button.swap").Click();
        }

        // Assert - with the safety on, the swap alone, at once
        Assert.Equal(
            (asked, asked == 0 ? string.Empty : "Swap places with Green's Pawn|Capture it", captures, 0),
            (
                shown,
                labels,
                this._page.Server.Submitted?.Action.Arguments.GetValueOrDefault("captures"),
                table.FindAll(".either-of").Count
            )
        );
    }

    [Fact]
    public void Click_WhenTheSafetyIsTurnedOffDuringTheTurn_OffersTakingThePiecesOfTheTeam()
    {
        // Arrange - Green's Pawn, Black's ally, on cell 1
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces = [.. view.Pieces, new PieceDto(1, "pawn", "Pawn", 2, 1)],
            Seats = [.. view.Seats, new SeatDto(2, "Green", 0, 0, "bot", "Midas", [])],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Render(parameters => parameters.Add(x => x.IsSafetyOn, false));
        Cell(table, 0).Click();

        // Assert
        Assert.True(Cell(table, 1).ClassList.Contains("target"));
    }

    [Fact]
    public void Click_WhenThePiecePickedUpCanTakeAnother_RingsThatOne()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [.. FakeGameServer.SeatZeroToMove.Pieces, new PieceDto(1, "pawn", "Pawn", 1, 3)],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            "mark|mark capture",
            string.Join("|", table.FindAll("circle.mark").Select(mark => mark.GetAttribute("class")))
        );
    }

    [Fact]
    public void Click_WhenThePiecePickedUpCanSwapWithAnother_DashesItsRing()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [.. FakeGameServer.SeatZeroToMove.Pieces, new PieceDto(1, "pawn", "Pawn", 1, 3)],
            LegalActions =
            [
                FakeGameServer.Pass,
                FakeGameServer.Forward,
                FakeGameServer.Leap with { Label = "Swap places with Yellow's Pawn" },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            "mark|mark swap",
            string.Join("|", table.FindAll("circle.mark").Select(mark => mark.GetAttribute("class")))
        );
    }

    [Fact]
    public void Choose_WhenAPrisonerMayEscape_OffersItOnceAndBlinksItsSquaresRingingAPieceItWouldTake()
    {
        // Arrange - Black's Boat, held by Yellow, may escape to cell 2, or to 3, taking Yellow's Pawn there
        this.Escapable();
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find(ComingPiece).Click();

        // Assert
        const string hint =
            "Now pick its destination: click a blinking circle to bring it back there, or any other square to cancel.";
        Assert.Equal(
            (1, "true", false, true, true, "mark placing|mark capture placing", hint),
            (
                table.FindAll(ComingPiece).Count,
                table.Find(ComingPiece).GetAttribute("aria-pressed"),
                Cell(table, 1).ClassList.Contains("target"),
                Cell(table, 2).ClassList.Contains("target"),
                Cell(table, 3).ClassList.Contains("target"),
                string.Join("|", table.FindAll("circle.mark").Select(mark => mark.GetAttribute("class"))),
                table.Find("p.hint").TextContent
            )
        );
    }

    [Fact]
    public void Click_WhenAMarkedSquareIsPickedForAPrisoner_SubmitsItsEscapeThere()
    {
        // Arrange
        this.Escapable();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find(ComingPiece).Click();

        // Act
        Cell(table, 3).Click();

        // Assert
        (string GameId, string Token, ActionDto Action)? submitted = this._page.Server.Submitted;
        Assert.Equal(
            (FakeGameServer.GameId, FakeGameServer.Token, FakeGameServer.Escape(3).Label),
            (submitted?.GameId, submitted?.Token, submitted?.Action.Label)
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Click_WhenAnythingElseIsPickedForAPrisoner_LeavesItAPrisoner(bool isButton)
    {
        // Arrange
        this.Escapable();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find(ComingPiece).Click();

        // Act
        if (isButton)
        {
            table.Find(ComingPiece).Click();
        }
        else
        {
            Cell(table, 1).Click();
        }

        // Assert
        Assert.Equal(
            (null, "false", 0),
            (
                this._page.Server.Submitted,
                table.Find(ComingPiece).GetAttribute("aria-pressed"),
                table.FindAll("circle.mark").Count
            )
        );
    }

    [Fact]
    public void Click_WhenThePieceIsPutDownWhereItCanGo_SubmitsThatMove()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 0).Click();

        // Act
        Cell(table, 1).Click();

        // Assert
        Assert.Equal(
            (FakeGameServer.GameId, FakeGameServer.Token, FakeGameServer.Forward),
            this._page.Server.Submitted
        );
    }

    [Fact]
    public void Click_WhenJustWatching_DoesNothing()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));

        // Act
        Cell(table, 0).Click();

        // Assert
        Assert.Equal(
            (null, "Black to move.", "Black human 0", "Yellow Random Boat 5", "turn"),
            (
                this._page.Server.Submitted,
                table.Find("p.status").TextContent,
                Text(table.FindAll("li.seat")[0]),
                Text(table.FindAll("li.seat")[1]),
                table.Find("div.turn").ClassName
            )
        );
    }

    [Fact]
    public void Render_WhenWatchingAPlayerWhoSignedIn_CallsThemByName()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                0,
                FakeGameServer.SeatZeroToMove.Seats[0] with { Player = "Ada" }
            ),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));

        // Assert
        Assert.Equal(
            ("Ada (Black) to move.", "Black Ada 0"),
            (table.Find("p.status").TextContent, Text(table.FindAll("li.seat")[0]))
        );
    }

    [Fact]
    public void Render_WhenSeatsAreStillOpen_OffersAnInvitationWithThePageAndTheGamesCode()
    {
        // Arrange
        this._page.Server.View = WithYellowOpen();

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (GameCode.InvitationTo(FakeGameServer.GameId, "Chaturaji 2027", PageContext.ServerUri), 0),
            (table.Find(".invite input.invitation").GetAttribute("value"), table.FindAll(".invite .copied").Count)
        );
    }

    [Theory]
    [InlineData(true, "Copied: paste it wherever you like.")]
    [InlineData(false, "The page may not copy here: select the text and copy it yourself.")]
    public void CopyInvitation_WhenAsked_PutsItOnTheClipboardOrSaysToCopyItByHand(bool isAllowed, string said)
    {
        // Arrange
        this._page.Server.View = WithYellowOpen();
        _ = this._page.JSInterop.Setup<bool>("zaturnava.copy", _ => true).SetResult(isAllowed);
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find(".invite button.copy-invitation").Click();

        // Assert
        Assert.Equal(
            (said.Trim(), GameCode.InvitationTo(FakeGameServer.GameId, "Chaturaji 2027", PageContext.ServerUri)),
            (
                table.Find(".invite .copied").TextContent.Trim(),
                (string)this._page.JSInterop.Invocations["zaturnava.copy"].Single().Arguments[0]!
            )
        );
    }

    /// <summary>Seat zero to move, Yellow's seat still open.</summary>
    private static GameViewDto WithYellowOpen() =>
        FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                1,
                FakeGameServer.SeatZeroToMove.Seats[1] with { Controller = "open", Bot = null, BotId = null }
            ),
            LegalActions = [],
        };

    [Fact]
    public void Render_WhenSeatsAreStillOpen_WaitsForThemToBeTaken()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats =
            [
                .. FakeGameServer.SeatZeroToMove.Seats.SetItem(
                    1,
                    FakeGameServer.SeatZeroToMove.Seats[1] with { Controller = "open", Bot = null, BotId = null }
                ),
                new SeatDto(2, "Green", 0, 0, "open", null, []),
            ],
            LegalActions = [],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (
                "Waiting for Yellow and Green to join: the game begins once every seat is taken.",
                SeatZero.GameId,
                DocsLinks.Bots
            ),
            (
                table.Find("p.status").TextContent,
                table.Find("p.ai-join code.game-id").TextContent,
                table.Find("p.ai-join a").GetAttribute("href")
            )
        );
    }

    [Theory]
    [InlineData(0, 0.0, 60.0, 1, "")]
    [InlineData(0, 44.2, 104.2, 0, "If no one comes, you may fill the open seats with bots in 45 s.")]
    [InlineData(2, 0.0, 60.0, 0, "If no one comes, you may fill the open seats with bots in 60 s.")]
    [InlineData(2, 0.0, 0.0, 1, "")]
    public void Render_WhenSeatsAreStillOpen_OffersToFillThemWithBotsOnceThePlayerMay(
        int firstArrival,
        double untilFirst,
        double untilAnyone,
        int buttons,
        string hint
    )
    {
        // Arrange
        this._page.Server.View = WaitingForYellow() with
        {
            Vacancy = new VacancyDto(firstArrival, untilFirst, untilAnyone),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (buttons, hint),
            (
                table.FindAll("button.fill").Count,
                string.Concat(table.FindAll("p.fill-wait").Select(wait => wait.TextContent))
            )
        );
    }

    [Fact]
    public void Fill_WhenClicked_HasBotsTakeTheOpenSeats()
    {
        // Arrange
        this._page.Server.View = WaitingForYellow() with { Vacancy = new VacancyDto(0, 0, 60) };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.fill").Click();

        // Assert
        Assert.Contains($"fill {FakeGameServer.GameId} {FakeGameServer.Token}", this._page.Server.Calls);
    }

    [Fact]
    public void Render_WhenAnOutsideBotInvitedHasNotTakenItsSeat_WaitsForItAndOffersToGoBackToSetup()
    {
        // Arrange - the user's spec of 2026-12-09, point 5: try again, choose other bots, or back to setup
        bool hasLeft = false;
        this._page.Server.View = InvitingYellow();
        IRenderedComponent<Table> table = this._page.Render<Table>(
            parameters => parameters.Add(x => x.Seating, SeatZero).Add(x => x.OnLeave, () => hasLeft = true)
        );

        // Act
        table.Find("button.back-to-setup").Click();

        // Assert
        Assert.Equal(
            ("Waiting for Yellow to join: the game begins once every seat is taken.", 1, 0, true),
            (
                table.Find("p.status").TextContent,
                table.FindAll("p.outside-invited").Count,
                table.FindAll("div.invite").Count,
                hasLeft
            )
        );
    }

    [Fact]
    public void Render_WhenTheGameIsOverWithASeatStillInvited_OffersNoWayBackToSetup()
    {
        // Arrange
        this._page.Server.View = InvitingYellow() with
        {
            Outcome = new OutcomeDto([0], "Abandoned", "The game was abandoned."),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Empty(table.FindAll("button.back-to-setup"));
    }

    [Fact]
    public void Render_WhenWatchingAGameWaitingForItsSeats_OffersNoWayToFillThem()
    {
        // Arrange
        this._page.Server.View = WaitingForYellow() with { Vacancy = new VacancyDto(0, 0, 0) };

        // Act
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));

        // Assert
        Assert.Equal((0, 0), (table.FindAll("button.fill").Count, table.FindAll("p.fill-wait").Count));
    }

    [Fact]
    public void ActionButton_WhenClicked_SubmitsTheAction()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.action").Click();

        // Assert
        Assert.Equal(FakeGameServer.Pass, this._page.Server.Submitted?.Action);
    }

    [Fact]
    public void ActionButton_WhenTheServerRefuses_SaysWhy()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Illegal, "Not now.");

        // Act
        table.Find("button.action").Click();

        // Assert
        Assert.Equal("Not now.", table.Find("p.problem").TextContent);
    }

    [Fact]
    public void Render_WhenAnotherSeatIsDeciding_WaitsWithoutOfferingActions()
    {
        // Arrange - nothing beyond seat 0 to move

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal(
            ("Black to move.", 0, false),
            (
                table.Find("p.status").TextContent,
                table.FindAll("button.action").Count,
                Cell(table, 0).ClassList.Contains("origin")
            )
        );
    }

    [Fact]
    public void Render_WhenTheGameCannotBeLoaded_SaysWhy()
    {
        // Arrange
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Illegal, "Not now.");

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("Not now.", 0, 0),
            (table.Find("p.problem").TextContent, table.FindAll("svg").Count, table.FindAll("p.status").Count)
        );
    }

    [Fact]
    public void Render_WhenTheServerHasNoSuchGame_SaysItIsGone()
    {
        // Arrange
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.NotFound, "There is no such game.");

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("This game is gone: the server no longer has it, perhaps because it was restarted.", 0),
            (table.Find(".gone p.problem").TextContent.Trim(), table.FindAll("svg").Count)
        );
    }

    [Fact]
    public void Render_WhenTheGamesRulesHaveChangedSince_SaysSoAndNothingElse()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Gone, "Rules changed: start a new one.");

        // Act
        table.Find("button.action").Click();

        // Assert
        Assert.Equal(
            ("Rules changed: start a new one.", 0, 0),
            (
                table.Find(".gone p.problem").TextContent.Trim(),
                table.FindAll("p.status").Count,
                table.FindAll(".turn").Count
            )
        );
    }

    [Fact]
    public void ActionButton_WhenTheGameIsGoneMeanwhile_PutsTheBoardAwayAndStopsAsking()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.NotFound, "There is no such game.");

        // Act
        table.Find("button.action").Click();

        // Assert
        Assert.Equal(
            (1, 0, 0, 2),
            (
                table.FindAll(".gone").Count,
                table.FindAll("svg").Count,
                table.FindAll("p.status").Count,
                this._page.Server.Calls.Count
            )
        );
    }

    [Fact]
    public void BackToTheLobby_WhenTheGameIsGone_ReturnsToTheLobby()
    {
        // Arrange
        bool hasLeft = false;
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.NotFound, "There is no such game.");
        IRenderedComponent<Table> table = this._page.Render<Table>(
            parameters => parameters.Add(x => x.Seating, SeatZero).Add(x => x.OnLeave, () => hasLeft = true)
        );

        // Act
        table.Find(".gone button.back").Click();

        // Assert
        Assert.True(hasLeft);
    }

    [Fact]
    public void Render_WhenTheGameIsOver_SaysSo()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = null };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal("The game is over.", table.Find("p.status").TextContent);
    }

    [Fact]
    public void Render_WhenDiceAreRolled_ShowsEachAndWhatItLetsMove()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Dice = [new DieDto(5, "Pawn or Raja"), new DieDto(2, "Horse")],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            "⚄ 5: Pawn or Raja|⚁ 2: Horse",
            string.Join("|", table.FindAll("ul.dice li").Select(die => die.TextContent))
        );
    }

    [Fact]
    public void Render_WhenDoublesMoveNothingButLetACapturedPieceEscape_GreysThemOutAndSaysSo()
    {
        // Arrange - double 5 moving nothing, and seat 0's captured Raja may escape home
        ActionDto escape = new(
            "escape",
            ImmutableSortedDictionary<string, string>.Empty.Add("actor", "0").Add("piece", "3").Add("home", "3")
        );
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Dice = [new DieDto(5, "Pawn or Raja", IsUsable: false), new DieDto(5, "Pawn or Raja", IsUsable: false)],
            LegalActions = [FakeGameServer.Pass, escape],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.All(
            table.FindAll("ul.dice li"),
            die => Assert.Equal(
                ("unusable", "Nothing it lets move can move now, but the doubles let a captured piece escape"),
                (die.ClassName, die.GetAttribute("title"))
            )
        );
    }

    [Fact]
    public void Render_WhenADieLetsNothingMove_GreysItOut()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Dice = [new DieDto(5, "Pawn or Raja"), new DieDto(2, "Horse", IsUsable: false)],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            [("", false), ("unusable", true)],
            table.FindAll("ul.dice li").Select(die => (die.ClassName ?? "", die.HasAttribute("title")))
        );
    }

    [Theory]
    [InlineData("everything", 3)]
    [InlineData("highlights", 0)]
    public void Render_WhenOlderEventsWereLetGo_SaysSoWhereTheyWere(string shown, int expected)
    {
        // Arrange - events 3 and 4 were let go; 2, a capture, was kept
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.log").SetResult(shown);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Log = [Captured, Moved with { Number = 5 }, Captured with { Number = 6 }],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            expected,
            table.FindAll("ol.events li").Select(item => item.ClassName).ToList().IndexOf("dropped") + 1
        );
    }

    [Fact]
    public void Render_WhenNothingWasLetGo_SaysNothingOfOlderEvents()
    {
        // Arrange - from the very first event
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.log").SetResult("everything");
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Log = [Rolled, Moved] };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Empty(table.FindAll("ol.events li.dropped"));
    }

    [Fact]
    public void Click_WhenOnlyTheHighlightsAreShown_ShowsEverythingAndRemembersIt()
    {
        // Arrange - nothing chosen yet, so only what scored is shown
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Log = [Rolled, Moved, Captured] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        (int, string) highlights =
            (table.FindAll("ol.events li").Count, table.Find("button.log-filter").GetAttribute("aria-pressed")!);

        // Act
        table.Find("button.log-filter").Click();

        // Assert
        Assert.Equal(((1, "true"), 3), (highlights, table.FindAll("ol.events li").Count));
        Assert.Equal(
            ["zaturnava.log", "everything"],
            this._page.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Fact]
    public void Render_WhenNoDiceAreRolled_ShowsNone()
    {
        // Arrange - nothing beyond seat 0 to move, with no dice

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Empty(table.FindAll("ul.dice"));
    }

    [Fact]
    public void Render_WhenThingsHaveHappened_ListsThemNewestFirstAndTintsTheLastMove()
    {
        // Arrange - the player chose to see everything
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.log").SetResult("everything");
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Log = [Rolled, Moved] };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("Yellow's Horse moved.|Yellow rolled 2 (Horse).", "event moved seat-1", false, true, true),
            (
                string.Join("|", table.FindAll("ol.events li").Select(happened => happened.TextContent)),
                table.Find("ol.events li").ClassName,
                Cell(table, 1).ClassList.Contains("last"),
                Cell(table, 2).ClassList.Contains("last"),
                Cell(table, 3).ClassList.Contains("last")
            )
        );
    }

    [Fact]
    public void Render_WhenAPieceWasLastCapturedInPlace_TintsOnlyTheCellItEmptied()
    {
        // Arrange - a capture in place told last, as the server tells it: its target, no cell from (report 786a8b62,
        // whose game froze for every watcher, the page failing on it)
        const string told = "Yellow's Swede on c3 captured Black's Amazon on d4, hemmed in.";
        EventDto inPlace = new(2, EventDto.Moved, 1, told, null, 1);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Log = [Rolled, Moved, inPlace] };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal((true, false, false), LastOf(table));
    }

    [Fact]
    public void Render_WhenAMoveConvertedAPiece_TintsTheConvertedCellWithTheMove()
    {
        // Arrange - the Horse's move from 2 to 3 converts the piece on 1 (the user, 2026-12-24: "briefly highlight
        // that targeted cell(s) are now vacant/converted")
        const string told = "Yellow converted Black's Pawn on a1: it is now theirs.";
        EventDto converted = new(2, EventDto.Captured, 1, told, null, 1);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Log = [Rolled, Moved, converted] };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal((true, true, true), LastOf(table));
    }

    private static (bool, bool, bool) LastOf(IRenderedComponent<Table> table) =>
        (
            Cell(table, 1).ClassList.Contains("last"),
            Cell(table, 2).ClassList.Contains("last"),
            Cell(table, 3).ClassList.Contains("last")
        );

    [Fact]
    public void TurnButtons_WhenClicked_TurnTheBoardAndBackToTheSeatsOwnView()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        string home = Turn(table);

        // Act
        table.Find("button.turn-right").Click();
        string right = Turn(table);
        table.Find("button.turn-left").Click();
        table.Find("button.turn-left").Click();
        string left = Turn(table);
        table.Find("button.turn-home").Click();

        // Assert
        Assert.Equal(
            ("rotate(0 0.5 -0.5)", "rotate(90 0.5 -0.5)", "rotate(270 0.5 -0.5)", "rotate(0 0.5 -0.5)"),
            (home, right, left, Turn(table))
        );
    }

    [Fact]
    public void TurnButtons_WhenTheGameCannotBeLoaded_AreNotShown()
    {
        // Arrange
        this._page.Server.Failure = new HttpRequestException("Asleep.");

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Empty(table.FindAll("button.turn-home"));
    }

    [Fact]
    public void TurnHome_WhenOnlyWatching_ShowsTheBoardUnturned()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));
        table.Find("button.turn-right").Click();

        // Act
        table.Find("button.turn-home").Click();

        // Assert
        Assert.Equal("rotate(0 0.5 -0.5)", Turn(table));
    }

    [Fact]
    public void Poll_WhenAPersonElsewhereIsDeciding_ShowsTheirMoves()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        IRenderedComponent<Table> table =
            page.Render<Table>(parameters => parameters.Add(x => x.Seating, Seating.Watching(FakeGameServer.GameId)));

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = null };

        // Assert
        table.WaitForAssertion(() => Assert.Equal("The game is over.", table.Find("p.status").TextContent));
    }

    [Fact]
    public void Poll_WhenABotIsDeciding_AdvancesTheGame()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        FakeGameServer server = page.Server;
        server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = 1, Version = 4 };

        // Act
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));

        // Assert - as the seat it holds sees the game, should its armies be drafted in secret
        table.WaitForAssertion(() =>
            Assert.Contains($"advance {FakeGameServer.GameId} 4 as {FakeGameServer.Token}", server.Calls)
        );
    }

    [Fact]
    public void Poll_WhenItIsThePlayersUntimedTurn_LooksAgainKeepingThePiecePickedUp()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));
        FakeGameServer server = page.Server;

        // Act - a poll may redraw the board between finding the cell and clicking it; then click again
        table.WaitForAssertion(() => Cell(table, 0).Click());

        // Assert
        table.WaitForAssertion(() => Assert.True(server.Calls.Count > 2));
        Assert.True(Cell(table, 0).ClassList.Contains("selected"));
    }

    [Theory]
    [MemberData(nameof(Sounds), DisableDiscoveryEnumeration = true)]
    public void Sound_WhenSomethingHappensAfterwards_PlaysTheMostTellingSound(EventDto[] happened, string expected)
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatOne));

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = null, Log = [.. happened] };

        // Assert
        table.WaitForAssertion(() => Assert.Equal("The game is over.", table.Find("p.status").TextContent));
        Assert.Equal(expected, string.Join(",", Played(page)));
    }

    public static TheoryData<EventDto[], string> Sounds =>
        new()
        {
            { [Rolled], "rolled" },
            { [Rolled, Moved], "moved" },
            { [Rolled, Moved, Captured], "captured" },
            { [new EventDto(4, EventDto.Passed, 1, "Black to play.", null, null)], string.Empty },
            { [Rolled, Escaped(1)], "rescued" },
            { [Rolled, Escaped(1), Escaped(0)], "alarm" },
            { [Rolled, RajaTaken(0)], "triumph" },
            { [Rolled, Escaped(1), RajaTaken(0)], "triumph" },
            { [Escaped(0), RajaTaken(0)], "alarm" },
            { [Escaped(0), RajaTaken(1)], "lament" },
            { [RajaBack(EventDto.Escaped, 1)], "restored" },
            { [RajaBack(EventDto.Escaped, 0)], "dread" },
            { [RajaBack(EventDto.Ransom, 0), RajaTaken(0)], "dread" },
            { [Power(EventDto.Command, 1, isOver: false)], "rally" },
            { [Power(EventDto.Command, 0, isOver: false)], "menace" },
            { [Power(EventDto.Command, 0, isOver: true)], "rally" },
            { [Power(EventDto.Command, 1, isOver: true)], "menace" },
            { [Power(EventDto.Empire, 1, isOver: false)], "glory" },
            { [Power(EventDto.Empire, 0, isOver: false)], "doom" },
            { [Power(EventDto.Command, 1, isOver: false), Power(EventDto.Empire, 0, isOver: false)], "doom" },
            { [RajaTaken(0), Power(EventDto.Command, 0, isOver: false)], "triumph,menace" },
            { [new EventDto(40, EventDto.Captured, 0, "Black took Yellow's Pawn.", null, null, 1)], "lost" },
            { [new EventDto(40, EventDto.Captured, 0, "Black took Yellow's Pawn.", null, null, 1), Moved], "lost" },
        };

    [Theory]
    [InlineData(new[] { 1 }, "victory")]
    [InlineData(new[] { 0 }, "defeat")]
    [InlineData(new int[0], "")]
    public void Sound_WhenTheGameEnds_PlaysVictoryOrDefeat(int[] winners, string expected)
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatOne));

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = null,
            Outcome = new OutcomeDto([.. winners], "over", "over"),
            Log = [new EventDto(50, EventDto.Ended, 0, "Over.", null, null)],
        };

        // Assert
        table.WaitForAssertion(() => Assert.Equal("over", table.Find("p.status").TextContent));
        Assert.Equal(expected, string.Join(",", Played(page)));
    }

    [Theory]
    [InlineData(1, new[] { 1 }, "victory", "Victory!")]
    [InlineData(0, new[] { 1 }, "defeat", "Defeat")]
    [InlineData(0, new int[0], "draw", "A draw")]
    [InlineData(-1, new[] { 1 }, "watched", "Yellow won")]
    public void Render_WhenTheGameIsOver_SaysHowItEndedAndMarksTheWinnersPoints(
        int seat,
        int[] winners,
        string result,
        string verdict
    )
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = null,
            Outcome = new OutcomeDto([.. winners], "agreement", "points decide"),
        };
        Seating seating = seat < 0
            ? Seating.Watching(FakeGameServer.GameId)
            : new Seating(FakeGameServer.GameId, new SeatClaim(seat, FakeGameServer.Token));

        // Act
        IRenderedComponent<Table> table = this.Render(seating);

        // Assert
        Assert.Equal(
            (true, verdict, winners.Length, winners.Length),
            (
                table.Find(".result").ClassList.Contains(result),
                table.Find(".result .verdict").TextContent,
                table.FindAll(".result .totals li.won .badge").Count,
                table.FindAll("section.team.won").Count
            )
        );
    }

    [Fact]
    public void Render_WhilePlaying_ShowsNoResult()
    {
        // Arrange - nothing beyond seat 0 to move

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal((0, 0), (table.FindAll(".result").Count, table.FindAll("section.team.won").Count));
    }

    [Fact]
    public void Sound_WhenOnlyWatchingAPieceEscapeAndARajaTaken_PlaysACapture()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        IRenderedComponent<Table> table =
            page.Render<Table>(parameters => parameters.Add(x => x.Seating, Seating.Watching(FakeGameServer.GameId)));

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = null, Log = [Escaped(0), RajaTaken(1)] };

        // Assert
        table.WaitForAssertion(() => Assert.Equal("The game is over.", table.Find("p.status").TextContent));
        Assert.Equal("captured", string.Join(",", Played(page)));
    }

    [Fact]
    public void Sound_WhenOnlyWatchingARajaComeBackAndCommandChange_PlaysAMove()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        IRenderedComponent<Table> table =
            page.Render<Table>(parameters => parameters.Add(x => x.Seating, Seating.Watching(FakeGameServer.GameId)));

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = null,
            Log = [RajaBack(EventDto.Escaped, 0), Power(EventDto.Command, 0, isOver: false)],
        };

        // Assert
        table.WaitForAssertion(() => Assert.Equal("The game is over.", table.Find("p.status").TextContent));
        Assert.Equal("moved", string.Join(",", Played(page)));
    }

    [Fact]
    public void Sound_WhenTheTurnComesRound_PlaysTheTurnSound()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = 1 };
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with { Log = [Moved] };

        // Assert
        table.WaitForAssertion(() => Assert.Equal("Your move.", table.Find("p.status").TextContent));
        Assert.Equal("turn", string.Join(",", Played(page)));
    }

    [Fact]
    public void Sound_WhenSoundIsOff_PlaysNothing()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        IRenderedComponent<Table> table = page.Render<Table>(
            parameters => parameters.Add(x => x.Seating, SeatOne).Add(x => x.IsSoundOn, false)
        );

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = null, Log = [Moved] };

        // Assert
        table.WaitForAssertion(() => Assert.Equal("The game is over.", table.Find("p.status").TextContent));
        Assert.Empty(Played(page));
    }

    [Fact]
    public void Leave_WhenClicked_ReturnsToTheLobby()
    {
        // Arrange
        bool hasLeft = false;
        IRenderedComponent<Table> table = this._page.Render<Table>(
            parameters => parameters.Add(x => x.Seating, SeatZero).Add(x => x.OnLeave, () => hasLeft = true)
        );

        // Act
        table.Find("button.leave").Click();

        // Assert
        Assert.True(hasLeft);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, null)]
    public void PlayAgain_WhenTheGameIsOver_StartsItAgainWithTheSameBotsInTheSameSeats(bool isSeated, int? seat)
    {
        // Arrange - Yellow is the Random bot
        this._page.Server.View = Over() with
        {
            Seats =
            [
                .. FakeGameServer.SeatZeroToMove.Seats
                    .Select(held => held with { BotId = held.Bot is null ? null : "random" }),
            ],
        };
        Seating? seated = null;
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters => parameters
            .Add(x => x.Seating, isSeated ? SeatZero : Seating.Watching(FakeGameServer.GameId))
            .Add(x => x.OnSeated, next => seated = next)
        );

        // Act
        table.Find("button.again").Click();

        // Assert
        Assert.Equal(
            ("chaturaji-2027", "person,random", seat),
            (
                this._page.Server.Created!.RulesetId,
                string.Join(',', this._page.Server.Created.Bots.Select(bot => bot ?? "person")),
                seated!.Claim?.Seat
            )
        );
    }

    [Theory]
    [InlineData("seats:,Hard", "chaturaji-2027", "oracle|solomon", "seats:,Hard")]
    [InlineData("seats:,Medium;rated", "chaturaji-2027", "midas", "seats:,Medium;rated")]
    [InlineData("seats:,Medium;by-rating", "chaturaji-2027", "midas", "seats:,Medium;by-rating")]
    [InlineData("seats:,Unknown", "chaturaji-2027", "random", "seats:,Unknown")]
    [InlineData("seats:,Hard", "gone", "random", "seats:,Hard")]
    [InlineData("seats:,", "chaturaji-2027", "random", null)]
    [InlineData("quick:9", "chaturaji-2027", "random", null)]
    [InlineData("nonsense", "chaturaji-2027", "random", null)]
    public void PlayAgain_WhenTheBotsWereLeftToChance_ChoosesThemAnewAsBefore(
        string picks,
        string rulesetId,
        string bots,
        string? kept
    )
    {
        // Arrange - Yellow was the Random bot, its strength as picked (the user's report of 2026-12-01, #450)
        this._page.Server.View = Over() with
        {
            RulesetId = rulesetId,
            Seats =
            [
                .. FakeGameServer.SeatZeroToMove.Seats
                    .Select(held => held with { BotId = held.Bot is null ? null : "random" }),
            ],
        };
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.picks." + FakeGameServer.GameId)
            .SetResult(picks);
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.again").Click();

        // Assert
        Assert.Equal(
            (true, kept),
            (
                bots.Split('|').Contains(this._page.Server.Created!.Bots[1]),
                this.PicksSaved()
            )
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayAgain_WhenItWasAQuickGame_ChoosesItsBotsAnewAsHard(bool isSeated)
    {
        // Arrange - a hard quick game; one watching it keeps its bots
        this._page.Server.View = Over();
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.picks." + FakeGameServer.GameId)
            .SetResult("quick:2");
        IRenderedComponent<Table> table = this.Render(isSeated ? SeatZero : Seating.Watching(FakeGameServer.GameId));

        // Act
        table.Find("button.again").Click();

        // Assert
        Assert.Equal(
            (isSeated ? 4 : FakeGameServer.SeatZeroToMove.Seats.Count, null, "quick:2"),
            (this._page.Server.Created!.Bots.Count, this._page.Server.Created.Bots[0], this.PicksSaved())
        );
    }

    [Theory]
    [InlineData(false, "Watch another|Watch again, same armies")]
    [InlineData(true, "Play again|Play again, same armies")]
    public void Render_WhenAGameOfBotsAloneIsOver_OffersToWatchAnotherUnlessSeated(bool isSeated, string expected)
    {
        // Arrange - the user, 2026-12-20: "instead of a play again button there should be be a 'Watch another' button
        // as the user hasn't actually played"
        GameViewDto over = Over();
        this._page.Server.View = over with
        {
            IsDealt = true,
            Seats = [.. over.Seats.Select(seat => seat with { BotId = "random" })],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(isSeated ? SeatZero : Seating.Watching(FakeGameServer.GameId));

        // Assert
        Assert.Equal(
            expected,
            string.Join('|', table.FindAll("button.again").Select(button => button.TextContent.Trim()))
        );
    }

    [Fact]
    public void Render_WhenAWatchedGameIsOverAndThePersonWaits_StartsAnotherToWatch()
    {
        // Arrange - the user, 2026-12-29: "maybe automatically start if they don't answer 'no' or exit the page in
        // some reasonable amount of time"
        _ = this._page.Services.AddSingleton(
            new TableSettings(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan)
            {
                // ticking every half of it: once before it is due, then once after, on however slow a machine
                WatchNextAfter = TimeSpan.FromSeconds(1),
            }
        );
        this._page.Server.View = WatchedOver();

        // Act
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));

        // Assert
        table.WaitForAssertion(() => Assert.NotNull(this._page.Server.Created), TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(false, "Next game in 30 s")]
    [InlineData(true, "")]
    public void Render_WhenAWatchedGameIsOver_CountsDownToTheNextUnlessSeated(bool isSeated, string expected)
    {
        // Arrange
        this._page.Server.View = WatchedOver();

        // Act
        IRenderedComponent<Table> table = this.Render(isSeated ? SeatZero : Seating.Watching(FakeGameServer.GameId));

        // Assert
        Assert.Equal(
            expected,
            string.Join('|', table.FindAll("p.watch-next").Select(next => next.FirstChild!.TextContent.Trim()))
        );
    }

    [Fact]
    public void StayHere_WhenClicked_StopsCountingDownToTheNextGame()
    {
        // Arrange
        this._page.Server.View = WatchedOver();
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));

        // Act
        table.Find("p.watch-next button").Click();

        // Assert
        Assert.Equal((0, null), (table.FindAll("p.watch-next").Count, this._page.Server.Created));
    }

    [Fact]
    public async Task WatchNextOnceOver_WhenShownAgain_NeitherRestartsTheCountdownNorStartsItAfterStay()
    {
        // Arrange - the game over shown again, as a look at it may show it: the countdown goes on from where it was
        GameViewDto over = WatchedOver();
        this._page.Server.View = over;
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));
        await table.InvokeAsync(() => table.Instance.WatchNextOnceOver(over));
        string counting = table.Find("p.watch-next").FirstChild!.TextContent.Trim();
        await table.Find("p.watch-next button").ClickAsync(new MouseEventArgs());

        // Act
        await table.InvokeAsync(() => table.Instance.WatchNextOnceOver(over));

        // Assert
        Assert.Equal(
            ("Next game in 30 s", 0),
            (counting, table.FindAll("p.watch-next").Count)
        );
    }

    /// <summary>A game of bots alone, over.</summary>
    private static GameViewDto WatchedOver()
    {
        GameViewDto over = Over();
        return over with { Seats = [.. over.Seats.Select(seat => seat with { BotId = "random" })] };
    }

    /// <summary>The bots' picks the browser was asked to keep for a game, if any.</summary>
    private string? PicksSaved() =>
        this._page.JSInterop.Invocations["zaturnava.save"]
            .Where(saved => ((string)saved.Arguments[0]!).StartsWith("zaturnava.picks.", StringComparison.Ordinal))
            .Select(saved => (string?)saved.Arguments[1])
            .LastOrDefault();

    [Fact]
    public void PlayAgain_WhenTheDealtGameIsOverAndTheSameArmiesAreChosen_DealsThemAgainAlikeAsBefore()
    {
        // Arrange - a dealt game, its armies alike
        this._page.Server.View = Over() with { IsDealt = true, AreArmiesAlike = true };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.same-armies").Click();

        // Assert
        Assert.Equal(
            ("Play again, same armies", true, FakeGameServer.GameId),
            (
                table.Find("button.same-armies").TextContent.Trim(),
                this._page.Server.Created!.AreArmiesAlike,
                this._page.Server.Created.ArmiesOf
            )
        );
    }

    [Fact]
    public void PlayAgain_WhenTheArmiesWereDrafted_HasThemDraftedAgain()
    {
        // Arrange
        this._page.Server.View = Over() with { IsDealt = true, IsDrafted = true };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.same-armies").Click();

        // Assert
        Assert.True(this._page.Server.Created!.IsDrafted);
    }

    [Fact]
    public void PlayAgain_WhenTheBoardWasSet_PlaysOnTheSameBoard()
    {
        // Arrange
        this._page.Server.View = Over() with { IsDealt = true, Board = new BoardSizeDto(12, 10, 4, 4) };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.same-armies").Click();

        // Assert
        Assert.Equal(new BoardSizeDto(12, 10, 4, 4), this._page.Server.Created!.Board);
    }

    [Fact]
    public void PlayAgain_WhenTheGameStartedFromAScenario_StartsFromItAgain()
    {
        // Arrange - the user's report of 2026-11-19: playing a scenario again should replay the scenario
        this._page.Server.View = Over() with { Scenario = "tafl-escape" };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.again").Click();

        // Assert
        Assert.Equal("tafl-escape", this._page.Server.Created!.Scenario);
    }

    [Fact]
    public void Render_WhileTheArmiesAreDrafted_TellsWhoDraftsAndThatTheScoresArePointsLeftToSpend()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { DraftLeft = [10, 20], DecidingSeat = 1 };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("Random (Yellow) is drafting their army.", "Points left to spend"),
            (table.Find("p.status").TextContent, table.Find("span.score").GetAttribute("title"))
        );
    }

    [Fact]
    public void Render_WhileTheArmiesAreDraftedInSecret_ShowsNoPointsLeftOfAnotherTeam()
    {
        // Arrange - Yellow's points left are hidden from Black
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DraftLeft = [10, null],
            DecidingSeat = 1,
            IsDraftSecret = true,
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            "Points left to spend: 0|Drafting in secret: ?",
            string.Join(
                "|",
                table.FindAll("span.score").Select(score => $"{score.GetAttribute("title")}: {score.TextContent}")
            )
        );
    }

    [Fact]
    public void Click_WhenTheThroneIsToBeSet_SetsItOnTheSquareClickedWithoutAChoiceFirst()
    {
        // Arrange - the throne may go on cell 1 or 2
        this.Drafting(left: 3, throne: true);
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 2).Click();

        // Assert
        Assert.Equal(
            ("Your turn to draft your army.", true, "throne 2"),
            (
                table.Find("p.status").TextContent,
                table.FindAll("p.draft-throne").Count == 1,
                $"{this._page.Server.Submitted?.Action.Kind} {this._page.Server.Submitted?.Action.Arguments["home"]}"
            )
        );
    }

    [Fact]
    public void Click_WhenThePalaceIsToBePlaced_DrawsItAboutTheSquareClickedButDoesNotBuildIt()
    {
        // Arrange - the palace may stand about cell 1 or 2; the board, two squares by two, lies within a step of either
        this.PlacingPalace();
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        Cell(table, 1).Click();

        // Assert - its wall is the board's edge, eight sides of squares; nothing is submitted yet
        Assert.Equal(
            (8, 1, true, false),
            (
                table.FindAll("path.line.palace").Count,
                table.FindAll("button.build-palace").Count,
                table.Find("p.draft-palace").TextContent.Contains("about c1", StringComparison.Ordinal),
                this._page.Server.Submitted is not null
            )
        );
    }

    [Fact]
    public void Click_WhenAnotherMarkedSquareIsClickedBeforeBuilding_MovesThePalaceThere()
    {
        // Arrange
        this.PlacingPalace();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 1).Click();

        // Act
        Cell(table, 2).Click();
        table.Find("button.build-palace").Click();

        // Assert
        Assert.Equal(
            "palace 2",
            $"{this._page.Server.Submitted?.Action.Kind} {this._page.Server.Submitted?.Action.Arguments["home"]}"
        );
    }

    [Fact]
    public void Render_WhenThePalaceIsToBePlacedAndNoneIsYet_SaysHowAndDrawsNoWall()
    {
        // Arrange
        this.PlacingPalace();

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (true, 0, 0),
            (
                table.Find("p.draft-palace").TextContent.Contains("at its centre", StringComparison.Ordinal),
                table.FindAll("path.line.palace").Count,
                table.FindAll("button.build-palace").Count
            )
        );
    }

    [Fact]
    public void Hover_WhenAPickedUpPieceMayGoThere_ShowsItThereAsAPreview()
    {
        // Arrange - Black's Raja picked up, to go to cell 1 or 3 (the user's report of 2026-11-15, I)
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("svg.board rect[data-cell='0']").Click();

        // Act
        table.Find("svg.board rect[data-cell='3']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        Assert.Equal("piece seat-0", table.Find("svg.board .preview g").GetAttribute("class"));
    }

    [Theory]
    [InlineData(true, 2, 1, 1)]
    [InlineData(false, 0, 0, 0)]
    public void Click_WhenAPieceThatMayNotMoveIsBlocked_MarksItsReachBlockersAndWhereItCannotGoWithHintsTillPutAway(
        bool areHintsShown,
        int blockers,
        int blocked,
        int reachable
    )
    {
        // Arrange - Yellow's Elephant on cell 3, which Black may not move, told blocked by pieces on cells 1 and 2,
        // and on a cell the board does not have, so that it cannot go to 0, and able to go to 2 (the user, 2026-12-09:
        // a barricade once it is clicked on, as its card is shown, whether or not it may move; 2026-12-10: "indicate
        // which piece is blocking and where the elephant can't go", each marked differently; then green circles
        // where it can go, all of them only with hints on, "training wheels")
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces =
            [
                .. view.Pieces,
                new PieceDto(9, "elephant", "Elephant", 1, 3) { Blockers = [1, 2, 999], Blocked = [0], Reach = [2] },
            ],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.AreHintsShown, areHintsShown)
        );
        (int, int, int) Marks() =>
        (
            table.FindAll("svg.board g.blocker").Count,
            table.FindAll("svg.board g.blocked").Count,
            table.FindAll("svg.board circle.reachable").Count
        );
        (int, int, int) before = Marks();

        // Act
        table.Find("svg.board rect[data-cell='3']").Click();
        (int, int, int) clicked = Marks();
        table.Find(".piece-card .close").Click();
        (int, int, int) putAway = Marks();

        // Assert
        Assert.Equal(((0, 0, 0), (blockers, blocked, reachable), (0, 0, 0)), (before, clicked, putAway));
    }

    [Theory]
    [InlineData(true, 1, 1)]
    [InlineData(false, 0, 0)]
    public void Click_WhenAPiecesMovesWouldTakeOrConvertFromAfar_MarksThoseWithHints(
        bool areHintsShown,
        int cuffs,
        int conversions
    )
    {
        // Arrange - Yellow's Elephant on cell 3, whose moves would take the piece on 1 from afar and convert that on 2
        // to Yellow's army (the user, 2026-12-11: "faint blinking handcuffs?" for pieces vikings and checkers could
        // capture, "faint blinking conversion colour?" for those converted)
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces =
            [
                .. view.Pieces,
                new PieceDto(9, "elephant", "Elephant", 1, 3) { Takes = [1, 999], Converts = [2] },
            ],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.AreHintsShown, areHintsShown)
        );

        // Act
        table.Find("svg.board rect[data-cell='3']").Click();

        // Assert
        Assert.Equal(
            (cuffs, conversions),
            (table.FindAll("svg.board g.takes").Count, table.FindAll("svg.board circle.converts.seat-1").Count)
        );
    }

    [Theory]
    [InlineData(true, "⇄,⇄,⚡,⇈,↯,↯,⚔")]
    [InlineData(false, "")]
    public void Click_WhenAPieceHasMovesBySpecialPowers_BadgesEachWithHints(bool areHintsShown, string badges)
    {
        // Arrange - Yellow's Raja on cell 3, which could castle to 1 with the rook on 0, take a leader flying on 2,
        // step two cells to 1, take in passing on 2 the piece on 0, and call a face-off with the leader on 2; and a
        // move to a cell the board does not have (the user, 2026-12-11: hints "about various special powers
        // including (without limitation) flying general, face-off, castling, en passant, etc.")
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces =
            [
                .. view.Pieces,
                new PieceDto(9, "raja", "Raja", 1, 3)
                {
                    Specials =
                    [
                        new SpecialMoveDto(1, "castling", 0),
                        new SpecialMoveDto(2, "flying-capture", null),
                        new SpecialMoveDto(1, "double-step", null),
                        new SpecialMoveDto(2, "in-passing", 0),
                        new SpecialMoveDto(2, "face-off", null),
                        new SpecialMoveDto(999, "face-off", null),
                    ],
                },
            ],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.AreHintsShown, areHintsShown)
        );

        // Act
        table.Find("svg.board rect[data-cell='3']").Click();

        // Assert
        IReadOnlyList<AngleSharp.Dom.IElement> shown = table.FindAll("svg.board g.special");
        Assert.Equal(
            (badges, areHintsShown ? 7 : 0, areHintsShown ? 2 : 0),
            (
                string.Join(",", shown.Select(badge => badge.QuerySelector("text")!.TextContent)),
                shown.Select(badge => badge.QuerySelector("title")!.TextContent).Distinct().Count(),
                shown.Count(badge => badge.ClassList.Contains("also"))
            )
        );
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Render_WhenAPieceFacesAWayItsMovesDependOn_DrawsAnArrowThatWayWithHints(bool areHintsShown, int arrows)
    {
        // Arrange - Yellow's Pawn on cell 3, facing up the board (the user, 2026-12-11: "a thin faint arrow showing
        // which way it can/will go")
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Pieces = [.. view.Pieces, new PieceDto(9, "pawn", "Pawn", 1, 3) { Facing = new FacingDto(0, 1) }],
        };

        // Act
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.AreHintsShown, areHintsShown)
        );

        // Assert - one arrow, in Yellow's ink, its path drawn
        IReadOnlyList<AngleSharp.Dom.IElement> shown = table.FindAll("svg.board g.facing.seat-1 path");
        Assert.Equal(
            (arrows, arrows),
            (shown.Count, shown.Count(path => path.GetAttribute("d")!.StartsWith('M')))
        );
    }

    [Theory]
    [InlineData(2, "Raja,Elephant")]
    [InlineData(1, "Raja")]
    public void Hover_WhenTheMoveTakesAnotherPieceAlong_ShowsThatPieceWhereItLandsToo(int from, string expected)
    {
        // Arrange - Black's Raja castling from cell 0 to 3, its Elephant on 2 going to 1 (the user's report of
        // 2026-11-19: the Rook should show where it will be moved to); or a piece the table does not see
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [new PieceDto(0, "raja", "Raja", 0, 0), new PieceDto(1, "elephant", "Elephant", 0, 2)],
            LegalActions =
            [
                new ActionDto(
                    "move",
                    ImmutableSortedDictionary<string, string>.Empty
                        .Add(ActionArguments.Actor, "0")
                        .Add(ActionArguments.From, "0")
                        .Add(ActionArguments.To, "3")
                )
                {
                    Partner = new PartnerMoveDto(from, 1),
                },
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("svg.board rect[data-cell='0']").Click();

        // Act
        table.Find("svg.board rect[data-cell='3']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        Assert.Equal(
            expected,
            string.Join(",", table.FindAll("svg.board .preview g.piece title").Select(title => title.TextContent))
        );
    }

    [Theory]
    [InlineData("2", 0)]
    [InlineData("3", 1)]
    public void Hover_ShowsAPreviewOnlyWhereAClickWouldPutSomething(string cell, int expected)
    {
        // Arrange - Black's Raja picked up, to go to cell 1 or 3, but not 2
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("svg.board rect[data-cell='0']").Click();

        // Act
        table.Find($"svg.board rect[data-cell='{cell}']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        Assert.Equal(expected, table.FindAll("svg.board .preview").Count);
    }

    [Theory]
    [InlineData("3", 0)]
    [InlineData("1", 1)]
    public void Leave_WhenThePointerLeavesASquare_TakesItsPreviewAwayUnlessItWentOnToAnother(
        string left,
        int expected
    )
    {
        // Arrange - the pointer gone from cell 1 onto cell 3
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("svg.board rect[data-cell='0']").Click();
        table.Find("svg.board rect[data-cell='1']").TriggerEvent("onmouseenter", new MouseEventArgs());
        table.Find("svg.board rect[data-cell='3']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Act
        table.Find($"svg.board rect[data-cell='{left}']").TriggerEvent("onmouseleave", new MouseEventArgs());

        // Assert
        Assert.Equal(expected, table.FindAll("svg.board .preview").Count);
    }

    [Fact]
    public void Hover_WhenAPieceDraftedMayBePlacedThere_ShowsThatPieceThere()
    {
        // Arrange - the Boat picked, to be placed on cell 1
        this.Drafting(left: 3, throne: false);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll("button.pick")[0].Click();

        // Act
        table.Find("svg.board rect[data-cell='1']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        Assert.Equal("Boat", table.Find("svg.board .preview g.piece title").TextContent);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Hover_WhenAPieceComingBackMayBePlacedThere_ShowsThatPieceThereIfItIsKnown(bool isKnown, int expected)
    {
        // Arrange - Black's Boat escaping, to come back onto cell 2; or something coming, the table knows not what
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Returning = isKnown ? new PrisonerDto(7, "boat", "Boat", 0) : null,
            LegalActions =
            [
                new ActionDto(
                    "return",
                    ImmutableSortedDictionary<string, string>.Empty
                        .Add(ActionArguments.Actor, "0")
                        .Add(ActionArguments.To, "2")
                ),
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("svg.board rect[data-cell='2']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        Assert.Equal(expected, table.FindAll("svg.board .preview g.piece").Count);
    }

    [Fact]
    public void Hover_WhenTheThroneMayBeSetThere_ShowsThePlayersThroneThere()
    {
        // Arrange
        this.Drafting(left: 3, throne: true);
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("svg.board rect[data-cell='2']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        _ = Assert.Single(table.FindAll("svg.board .preview rect.throne.seat-0"));
    }

    [Fact]
    public void Hover_WhenThePalaceMayBePlacedAboutIt_ShowsItsWall()
    {
        // Arrange
        this.PlacingPalace();
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("svg.board rect[data-cell='2']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        Assert.NotEmpty(table.FindAll("svg.board .preview path.line.palace"));
    }

    [Fact]
    public void Hover_WhenNothingIsBeingPlacedOrMoved_ShowsNothing()
    {
        // Arrange - nothing picked up: the Raja's own square may be clicked, but puts nothing there
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("svg.board rect[data-cell='0']").TriggerEvent("onmouseenter", new MouseEventArgs());

        // Assert
        Assert.Empty(table.FindAll("svg.board .preview"));
    }

    /// <summary>The player drafting, their palace to be placed about cell 1 or 2.</summary>
    private void PlacingPalace() =>
        this._page.Server.View = DraftingView(3, throne: false) with
        {
            LegalActions =
            [
                Placed("palace", null, 1, "Your palace"),
                Placed("palace", null, 2, "Your palace"),
                Filling,
            ],
        };

    [Fact]
    public void Change_WhenThePlayerDraftingAsksForEveryPiece_ListsThemAllGreyingWhatTheyCannotAfford()
    {
        // Arrange - 3 left: the Raja, at 5, is too dear, and so at first not listed
        this.Drafting(left: 3, throne: false);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        string affordable = string.Join("|", table.FindAll(".draft-table .name").Select(name => name.TextContent));

        // Act
        table.Find("input.draft-affordable").Change(false);

        // Assert
        Assert.Equal(
            (
                "Boat|Pawn",
                "Raja|Boat|Pawn",
                "unaffordable",
                true,
                "Moves forward; captures: diagonally forward",
                "Pick a piece above, then a marked square of your kingdom for it."
            ),
            (
                affordable,
                string.Join("|", table.FindAll(".draft-table .name").Select(name => name.TextContent)),
                table.FindAll(".draft-table tbody tr")[0].GetAttribute("class"),
                table.FindAll("button.pick")[0].HasAttribute("disabled"),
                table.FindAll(".draft-table td.moves")[2].TextContent,
                table.Find("p.draft-place").TextContent.Trim()
            )
        );
    }

    [Theory]
    [InlineData("Cavalry", "", false, "Boat", "draft-kin")]
    [InlineData("", "Forward", false, "Pawn", "draft-bearing")]
    [InlineData("", "", true, "Boat|Pawn", "draft-bearing")]
    public void Change_WhenTheDraftIsFiltered_ListsOnlyThePiecesLetThrough(
        string pieceClass,
        string bearing,
        bool isAffordableOnly,
        string expected,
        string subFilter
    )
    {
        // Arrange
        this.Drafting(left: 3, throne: false);
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("select.draft-class").Change(pieceClass);
        if (bearing.Length > 0)
        {
            table.Find("select.draft-bearing").Change(bearing);
        }

        table.Find("input.draft-affordable").Change(isAffordableOnly);

        // Assert
        Assert.Equal(
            (expected, 1),
            (
                string.Join("|", table.FindAll(".draft-table .name").Select(name => name.TextContent)),
                table.FindAll($"select.{subFilter}").Count
            )
        );
    }

    [Theory]
    [InlineData("Piece", "Boat|Pawn|Raja", "ascending", "Piece ▲")]
    [InlineData("Piece,Piece", "Raja|Pawn|Boat", "descending", "Piece ▼")]
    [InlineData("Class,Class", "Pawn|Boat|Raja", "descending", "Class ▼")]
    [InlineData("Moves,Moves", "Raja|Pawn|Boat", "descending", "Moves ▼")]
    [InlineData("Piece,Cost", "Pawn|Boat|Raja", "ascending", "Cost ▲")]
    public void Click_WhenAColumnHeadingOfTheDraftIsClicked_SortsByItTheOtherWayOnASecondClick(
        string clicks,
        string expected,
        string sort,
        string heading
    )
    {
        // Arrange - every piece listed: the Raja (Leader, 5, Steps), the Boat (Cavalry, 2, Leaps), the Pawn
        // (Infantry, 1, Moves forward)
        this.Drafting(left: 3, throne: false);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("input.draft-affordable").Change(false);

        // Act
        foreach (string column in clicks.Split(','))
        {
            table.Find($"button.sort[data-column={column}]").Click();
        }

        // Assert - the column last clicked sorted, the others not
        string last = clicks.Split(',')[^1];
        Assert.Equal(
            (expected, sort, 3, heading),
            (
                string.Join("|", table.FindAll(".draft-table .name").Select(name => name.TextContent)),
                table.Find($"button.sort[data-column={last}]").ParentElement!.GetAttribute("aria-sort"),
                table.FindAll(".draft-table th[aria-sort=none]").Count,
                table.Find($"button.sort[data-column={last}]").TextContent.Trim()
            )
        );
    }

    [Theory]
    [InlineData("Cavalry", 1)]
    [InlineData("Infantry", 0)]
    public void Change_WhenTheFiltersHideThePiecePickedToDraft_LetsItGo(string pieceClass, int picked)
    {
        // Arrange - the Boat, Cavalry, picked
        this.Drafting(left: 3, throne: false);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll("button.pick")[0].Click();

        // Act
        table.Find("select.draft-class").Change(pieceClass);

        // Assert
        Assert.Equal(
            (picked, picked),
            (table.FindAll("button.pick[aria-pressed=true]").Count, table.FindAll("aside.piece-card").Count)
        );
    }

    [Fact]
    public async Task Poll_WhenThePlayersTurnToDraftComesRoundAgain_KeepsTheFiltersAsTheyLeftThem()
    {
        // Arrange - the player lists Infantry only, then another seat drafts; the filter is found and changed in one
        // go, so that a poll cannot render the table anew in between
        await using PageContext page = new(TimeSpan.FromMilliseconds(10));
        page.Server.View = DraftingView(left: 3, throne: false);
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));
        await table.InvokeAsync(
            () => table.Find("select.draft-class").ChangeAsync(new ChangeEventArgs { Value = "Infantry" })
        );
        page.Server.View = page.Server.View with { DecidingSeat = 1, Version = 2 };
        await table.WaitForAssertionAsync(
            () => Assert.Empty(table.FindAll("select.draft-class")),
            TimeSpan.FromSeconds(10)
        );

        // Act
        page.Server.View = DraftingView(left: 3, throne: false) with { Version = 3 };

        // Assert
        await table.WaitForAssertionAsync(
            () => Assert.Equal(
                ("Infantry", "Pawn"),
                (
                    table.Find("select.draft-class").GetAttribute("value"),
                    string.Join("|", table.FindAll(".draft-table .name").Select(name => name.TextContent))
                )
            ),
            TimeSpan.FromSeconds(10)
        );
    }

    [Fact]
    public void Click_WhenAPiecePickedToDraftIsPlaced_DraftsItThereHavingShownItsCard()
    {
        // Arrange
        this.Drafting(left: 3, throne: false);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll("button.pick")[0].Click();
        string card = $"{table.Find("aside.piece-card h2").TextContent} from {table.Find("dd.origin").TextContent}";
        string hint = table.Find("p.draft-place").TextContent.Trim();

        // Act
        Cell(table, 1).Click();

        // Assert
        Assert.Equal(
            ("Boat from Chaturaji", "Now click a marked square of your kingdom for it.", "draft boat 1"),
            (
                card,
                hint,
                $"{this._page.Server.Submitted?.Action.Kind} {this._page.Server.Submitted?.Action.Arguments["piece"]} "
                + this._page.Server.Submitted?.Action.Arguments["home"]
            )
        );
    }

    [Fact]
    public void Click_WhenThePlayerDraftingAllAtOnceChoosesToTakeBackAPiece_TakesBackTheOneClicked()
    {
        // Arrange - a Boat picked, then taking back the piece on cell 2 chosen instead
        this._page.Server.View = DraftingView(3, throne: false) with
        {
            LegalActions = DraftingView(3, throne: false).LegalActions
                .Add(Placed("undraft", null, 2, "Take back a piece"))
                .Add(Placed("throne", null, 1, "Move your throne")),
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll("button.pick")[0].Click();
        string changes =
            string.Join("|", table.FindAll("button.draft-change").Select(button => button.TextContent.Trim()));
        table.FindAll("button.draft-change")[0].Click();

        // Act
        Cell(table, 2).Click();

        // Assert
        Assert.Equal(
            ("Take back a piece|Move your throne", "undraft 2"),
            (
                changes,
                $"{this._page.Server.Submitted?.Action.Kind} {this._page.Server.Submitted?.Action.Arguments["home"]}"
            )
        );
    }

    [Fact]
    public void Click_WhenThePickedPieceIsPickedAgainOrItsCardClosed_LetsItGoOrHidesTheCard()
    {
        // Arrange
        this.Drafting(left: 3, throne: false);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll("button.pick")[0].Click();
        table.Find("aside.piece-card button.close").Click();
        int cardsClosed = table.FindAll("aside.piece-card").Count;

        // Act
        table.FindAll("button.pick")[0].Click();

        // Assert
        Assert.Equal((0, false), (cardsClosed, Cell(table, 1).ClassList.Contains("target")));
    }

    [Fact]
    public void Choose_WhenAPrisonerIsChosenToEscape_ShowsItsCard()
    {
        // Arrange
        this.Escapable();
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find(ComingPiece).Click();

        // Assert
        Assert.Equal(("Boat", 0), (table.Find("aside.piece-card h2").TextContent, table.FindAll("dd.square").Count));
    }

    [Fact]
    public void Click_WhenAPrisonerForHireIsPickedThenHired_ShowsItsCardThenHiresIt()
    {
        // Arrange - Yellow's Horse 9, Black's prisoner, for hire, listed as a piece (playtest 2026-11-15, J1, J2)
        ActionDto hire = Hire();
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [hire, FakeGameServer.Pass] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        int buttons = table.FindAll(".actions button").Count;
        table.Find(".hiring button.prisoner").Click();
        string card = table.Find("aside.piece-card h2").TextContent;
        (string?, string?) before = (table.Find(".hiring button.prisoner").GetAttribute("aria-pressed"),
            this._page.Server.Submitted?.Action.Label);

        // Act
        table.Find("button.action.hire").Click();

        // Assert
        Assert.Equal(
            (0, "Horse", ("true", (string?)null), hire.Label),
            (buttons, card, before, this._page.Server.Submitted?.Action.Label)
        );
    }

    [Fact]
    public void Click_WhenAPrisonerForHireIsPickedAgain_LetsItGo()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [Hire(), FakeGameServer.Pass] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find(".hiring button.prisoner").Click();

        // Act
        table.Find(".hiring button.prisoner").Click();

        // Assert
        Assert.Equal(
            ("false", 0, 0),
            (
                table.Find(".hiring button.prisoner").GetAttribute("aria-pressed"),
                table.FindAll("button.action.hire").Count,
                table.FindAll("aside.piece-card").Count
            )
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Click_WhenAPrisonerForHireIsShownAndItsCardClosed_KeepsItPickedOrHidesNoCardWhenCardsAreOff(
        bool areCardsShown
    )
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [Hire(), FakeGameServer.Pass] };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.AreCardsShown, areCardsShown)
        );
        table.Find(".hiring button.prisoner").Click();

        // Act
        foreach (AngleSharp.Dom.IElement close in table.FindAll("aside.piece-card button.close"))
        {
            close.Click();
        }

        // Assert
        Assert.Equal((0, 1), (table.FindAll("aside.piece-card").Count, table.FindAll("button.action.hire").Count));
    }

    [Fact]
    public void Click_WhenAPrisonerForHireIsPickedAgainAfterItsCardWasClosed_ShowsTheCardAgain()
    {
        // Arrange - picked, its card closed
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [Hire(), FakeGameServer.Pass] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find(".hiring button.prisoner").Click();
        table.Find("aside.piece-card button.close").Click();

        // Act
        table.Find(".hiring button.prisoner").Click();

        // Assert
        Assert.Equal(
            ("Horse", "true"),
            (
                table.Find("aside.piece-card h2").TextContent,
                table.Find(".hiring button.prisoner").GetAttribute("aria-pressed")
            )
        );
    }

    [Theory]
    [InlineData(true, "Horse")]
    [InlineData(false, null)]
    public void Click_WhenAPrisonerForHireIsPickedWhileAnotherCardIsOpen_ShowsItsCardInsteadOnlyWithCardsOn(
        bool areCardsShown,
        string? expected
    )
    {
        // Arrange - Black's Boat going home, its card open (the user's report of 2026-11-19, of a Dragon Horse)
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Returning = new PrisonerDto(7, "boat", "Boat", 0),
            LegalActions = [Hire(), FakeGameServer.Pass],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.AreCardsShown, areCardsShown)
        );

        // Act
        table.Find(".hiring button.prisoner").Click();

        // Assert
        Assert.Equal(expected, table.FindAll("aside.piece-card h2").SingleOrDefault()?.TextContent);
    }

    [Fact]
    public void Click_WhenTheBoardIsClickedAfterAPrisonerForHireWasPicked_ShowsTheBoardsCardInstead()
    {
        // Arrange - the Horse for hire picked, its card open
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [Hire(), FakeGameServer.Pass] };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find(".hiring button.prisoner").Click();

        // Act
        table.Find("svg.board rect[data-cell='0']").Click();

        // Assert
        Assert.NotEqual("Horse", table.Find("aside.piece-card h2").TextContent);
    }

    [Theory]
    [InlineData(false, false, "action hand-over seat-2|action pass primary urged|end-game defeat")]
    [InlineData(false, true, "action hand-over seat-2|action pass primary urged|end-game defeat")]
    [InlineData(true, false, "action hand-over seat-2|action pass primary|end-game defeat")]
    public void Render_WhenThePlayerMayHandOverOrPass_ShowsThemBesideEndGamePassingTheCallToActionIfNothingElseIs(
        bool mayMove,
        bool mayHire,
        string expected
    )
    {
        // Arrange - Black may let Green take over, or pass, and perhaps move too, or hire, which is a choice, not the
        // way on (playtest 2026-11-15, X1; and 2026-11-19: one clear call to action, even with prisoners for hire);
        // with pieces to move, still the call, not urged (the user's word of 2026-11-20: grey was too understated)
        ActionDto handOver = new(
            "hand-over",
            ImmutableSortedDictionary<string, string>.Empty.Add(ActionArguments.Actor, "0").Add("regent", "2")
        )
        {
            Label = "Let Green take over",
        };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            LegalActions =
            [
                .. FakeGameServer.SeatZeroToMove.LegalActions.Where(action => mayMove && action.Kind == "move"),
                .. mayHire ? [Hire()] : ImmutableList<ActionDto>.Empty,
                FakeGameServer.Pass,
                handOver,
            ],
            Seats =
            [
                FakeGameServer.SeatZeroToMove.Seats[0] with { MayProposeEnd = true },
                .. FakeGameServer.SeatZeroToMove.Seats.Skip(1),
            ],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (expected, 0),
            (
                string.Join('|', table.FindAll(".end-area button").Select(button => button.ClassName)),
                table.FindAll(".actions button").Count
            )
        );
    }

    [Theory]
    [InlineData(true, ".coming button.prisoner", "Escape Black's Boat, held by Yellow")]
    [InlineData(false, ".actions button.choose", null)]
    public void Choose_WhenAChoiceBringsAPieceOrNot_ShowsThePieceOrItsWordsPressed(
        bool isComing,
        string selector,
        string? title
    )
    {
        // Arrange - a piece listed as ransoms are, not a large button (playtest 2026-11-15, J1)
        ActionDto escape = FakeGameServer.Escape(2);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            LegalActions = [isComing ? escape : escape with { Coming = null }, FakeGameServer.Pass],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find(selector).Click();

        // Assert
        Assert.Equal(
            (1, title, "true"),
            (
                table.FindAll(selector).Count,
                table.Find(selector).GetAttribute("title"),
                table.Find(selector).GetAttribute("aria-pressed")
            )
        );
    }

    [Fact]
    public void Render_WhenThePlayersPieceIsGoingHome_ShowsItsCard()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Returning = new PrisonerDto(7, "boat", "Boat", 0),
            LegalActions = [],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal("Boat", table.Find("aside.piece-card h2").TextContent);
    }

    [Theory]
    [InlineData("Othello", "Othello-inspired")]
    [InlineData("Chaturaji", "Chaturaji")]
    public void Click_WhenAPieceOfAGamesFamilyIsPicked_TellsItsOriginOnlyInspiredByOthelloSo(
        string origin,
        string told
    )
    {
        // Arrange - the user, 2026-12-22: "we should be accurate that these are Othello inspired pieces and not
        // actual Othello pieces"
        GameViewDto view = DraftingView(left: 3, throne: false);
        this._page.Server.View = view with
        {
            DraftKinds =
            [
                .. view.DraftKinds.Select(kind => kind.Origin is null ? kind : kind with { Origin = origin }),
            ],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.FindAll("button.pick")[0].Click();

        // Assert
        Assert.Equal(told, table.Find("dd.origin").TextContent);
    }

    /// <summary>
    /// Black drafting, with <paramref name="left"/> to spend, from a Raja (5), a Boat (2) and a Pawn (1): its throne
    /// to set on cell 1 or 2, if <paramref name="throne"/>; else any it can pay for on cell 1.
    /// </summary>
    private void Drafting(int left, bool throne) => this._page.Server.View = DraftingView(left, throne);

    /// <summary>The game as <see cref="Drafting"/> sets it.</summary>
    private static GameViewDto DraftingView(int left, bool throne) =>
        FakeGameServer.SeatZeroToMove with
        {
            DraftLeft = [left, 0],
            DraftKinds =
            [
                new PieceKindDto("raja", "Raja", 5) { Class = "Leader", Bearing = "Every way", Moves = ["Steps"] },
                new PieceKindDto("boat", "Boat", 2)
                {
                    Class = "Cavalry",
                    Kin = "Horse",
                    Origin = "Chaturaji",
                    Moves = ["Leaps"],
                },
                new PieceKindDto("pawn", "Pawn", 1)
                {
                    Class = "Infantry",
                    Bearing = "Forward",
                    Moves = ["Moves forward"],
                    Captures = ["diagonally forward"],
                    Restrictions = ["Never back"],
                },
            ],
            LegalActions = throne
                ? [Placed("throne", null, 1, "Your throne"), Placed("throne", null, 2, "Your throne"), Filling]
                : [Placed("draft", "boat", 1, "Boat, 2"), Placed("draft", "pawn", 1, "Pawn, 1"), Filling],
        };

    private static readonly ActionDto Filling =
        new("fill-army", ImmutableSortedDictionary<string, string>.Empty.Add("actor", "0"))
        {
            Label = "Fill the rest of my army at random, and be done",
        };

    private static ActionDto Placed(string kind, string? piece, int home, string choice) =>
        new(
            kind,
            ImmutableSortedDictionary<string, string>.Empty
                .Add("actor", "0")
                .Add("home", home.ToString(CultureInfo.InvariantCulture))
                .AddRange(piece is null ? [] : [KeyValuePair.Create("piece", piece)])
        )
        {
            Choice = choice,
        };

    [Theory]
    [InlineData("player", null, "player ")]
    [InlineData(null, "Gus", " Gus")]
    public void TakeOver_WhenAWatcherTakesABotsSeat_SitsThemThereByTheTokenGiven(
        string? player,
        string? nickname,
        string asked
    )
    {
        // Arrange - Yellow is the Random bot; the watcher signed in, or a guest by a nickname
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult(player);
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.nickname").SetResult(nickname);
        this._page.Server.View = WithRandomAtYellow(FakeGameServer.SeatZeroToMove);
        Seating? seated = null;
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters => parameters
            .Add(x => x.Seating, Seating.Watching(FakeGameServer.GameId))
            .Add(x => x.OnSeated, next => seated = next)
        );

        // Act
        table.Find(".seat-1 button.take-over").Click();

        // Assert
        Assert.Equal(
            (1, new Seating(FakeGameServer.GameId, new SeatClaim(1, FakeGameServer.Token)), true),
            (
                table.FindAll("button.take-over").Count,
                seated,
                this._page.Server.Calls.Contains($"take over {FakeGameServer.GameId} 1 {asked}")
            )
        );
    }

    [Theory]
    [InlineData("a guest")]
    [InlineData("seated")]
    [InlineData("over")]
    public void Render_WhenAGuestAtAGameForPlayersOrSomeoneSeatedWatchesOrTheGameIsOver_OffersNoSeatToTakeOver(
        string who
    )
    {
        // Arrange - the game only for players signed in
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player")
            .SetResult(who == "a guest" ? null : "player");
        this._page.Server.View =
            WithRandomAtYellow(who == "over" ? Over() : FakeGameServer.SeatZeroToMove) with { IsForPlayers = true };

        // Act
        IRenderedComponent<Table> table =
            this.Render(who == "seated" ? SeatZero : Seating.Watching(FakeGameServer.GameId));

        // Assert
        Assert.Empty(table.FindAll("button.take-over"));
    }

    [Theory]
    [InlineData("player", 1)]
    [InlineData(null, 0)]
    public void ReportBug_WhenSignedInOrNot_IsOfferedOnlyToAPlayerSignedInAsTheFootersBugIcon(
        string? token,
        int expected
    )
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult(token);

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(expected, table.FindAll("footer button.report-bug[title='Report a bug']").Count);
        Assert.Equal(expected, table.FindAll("button.report-bug").Count);
        // at the far right, with the settings, not a row of its own (the user's report of 2026-12-05)
        Assert.Equal(expected, table.FindAll("footer .bar-end > button.report-bug:last-child").Count);
    }

    [Theory]
    [InlineData("kept")]
    [InlineData("lapsed")]
    [InlineData("failed")]
    public void ReportBug_WhenSent_KeepsWhatThePlayerSaysWithWhatThePageShowsOrSaysWhyNot(string outcome)
    {
        // Arrange - a cell selected; the sign-in lapsed, or the server down, as the case may be
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult("player");
        this._page.Server.Players = outcome == "lapsed"
            ? this._page.Server.Players
            : this._page.Server.Players.SetItem("player", new PlayerDto("ada", "Ada"));
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("svg.board rect[data-cell='0']").Click();
        table.Find("button.report-bug").Click();
        table.Find("textarea.bug-description").Change("The Guard is outside!");
        this._page.Server.SignInFailure = outcome == "failed" ? new HttpRequestException("down") : null;

        // Act
        table.Find("button.send-report").Click();

        // Assert
        (string GameId, string Token, ReportBugRequest Request)? sent =
            this._page.Server.Reported.IsEmpty ? null : this._page.Server.Reported[0];
        Assert.Equal(
            outcome switch
            {
                "kept" => ("The Guard is outside!", 0, true, 0),
                _ => (null, null, false, 1),
            },
            (
                sent?.Request.Description,
                sent?.Request.SelectedCell,
                table.FindAll("p.reported").Count == 1,
                table.FindAll(".dialog.reporting p.problem").Count
            )
        );
    }

    [Fact]
    public void ReportBug_WhenClosedAndOpenedAgain_StartsAfresh()
    {
        // Arrange - one report sent
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult("player");
        this._page.Server.Players = this._page.Server.Players.SetItem("player", new PlayerDto("ada", "Ada"));
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("button.report-bug").Click();
        table.Find("textarea.bug-description").Change("Odd.");
        table.Find("button.send-report").Click();
        table.Find("button.close-report").Click();
        int closed = table.FindAll(".dialog.reporting").Count;

        // Act
        table.Find("button.report-bug").Click();

        // Assert
        string said = table.Find("textarea.bug-description").GetAttribute("value") ?? string.Empty;
        Assert.Equal((0, string.Empty, 0), (closed, said, table.FindAll("p.reported").Count));
    }

    private static GameViewDto WithRandomAtYellow(GameViewDto view) =>
        view with
        {
            Seats = [.. view.Seats.Select(held => held with { BotId = held.Bot is null ? null : "random" })],
        };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayAgain_WhenTheGameWasOrWasNotForPlayersOnly_IsAsItWas(bool isForPlayers)
    {
        // Arrange
        this._page.Server.View = Over() with { IsForPlayers = isForPlayers };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.again").Click();

        // Assert
        Assert.Equal(isForPlayers, this._page.Server.Created!.IsForPlayers);
    }

    [Fact]
    public void QuickGame_WhenTheGameIsOver_SitsAtSomeSeatWithEachBotOnceAmongTheOthers()
    {
        // Arrange
        this._page.Server.View = Over();
        Seating? seated = null;
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters => parameters
            .Add(x => x.Seating, SeatZero)
            .Add(x => x.OnSeated, next => seated = next)
        );

        // Act
        table.Find("button.quick").Click();

        // Assert
        ImmutableList<string?> bots = this._page.Server.Created!.Bots;
        Assert.Equal(
            (3, true),
            (bots.OfType<string>().Distinct(StringComparer.Ordinal).Count(), bots[seated!.Claim!.Seat] is null)
        );
    }

    [Fact]
    public void Again_WhileTheGameGoesOn_IsNotOffered()
    {
        // Arrange - nothing beyond the game, still going on

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Empty(table.FindAll("button.again"));
    }

    /// <summary>Seat 0 to move, which may propose ending the game if <paramref name="mayPropose"/>.</summary>
    private static GameViewDto Proposable(bool mayPropose) =>
        FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                0,
                FakeGameServer.SeatZeroToMove.Seats[0] with { MayProposeEnd = mayPropose }
            ),
        };

    /// <summary>Seat <paramref name="deciding"/> asked whether to end the game; Yellow proposed, giving up.</summary>
    private static GameViewDto Proposed(int deciding) =>
        FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = deciding,
            Proposal = new EndProposalDto(1, Resigns: true),
            SecondsLeft = 60,
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                1,
                FakeGameServer.SeatZeroToMove.Seats[1] with { HasGivenUp = true }
            ),
            LegalActions = [Answer(deciding, agrees: true), Answer(deciding, agrees: false)],
        };

    private static ActionDto Answer(int seat, bool agrees) =>
        new(
            "answer-end",
            ImmutableSortedDictionary<string, string>.Empty
                .Add(ActionArguments.Actor, seat.ToString(CultureInfo.InvariantCulture))
                .Add("agrees", agrees ? "true" : "false")
        )
        {
            Label = agrees ? "Agree to end the game" : "Keep playing",
        };

    private static GameViewDto Over() =>
        FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = null,
            Outcome = new OutcomeDto([1], "one-team-left", "Yellow won: only one team has pieces left."),
        };

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<Table> table, int id) =>
        table.Find($"rect[data-cell='{id}']");

    /// <summary>The piece card's labelled facts, each label and its value, as words: "Owner Black Square c0".</summary>
    private static string Facts(IRenderedComponent<Table> table) =>
        string.Join(
            " ",
            table.FindAll(".piece-card .facts dt, .piece-card .facts dd").Select(fact => fact.TextContent)
        );

    /// <summary>A square of the piece card's diagram.</summary>
    private static AngleSharp.Dom.IElement Square(IRenderedComponent<Table> table, int id) =>
        table.Find($".move-diagram .square[data-cell='{id}']");

    private static string Text(AngleSharp.Dom.IElement element) =>
        string.Join(' ', element.Children.Select(child => child.TextContent.Trim()).Where(text => text.Length > 0));

    private static string Turn(IRenderedComponent<Table> table) =>
        table.Find("svg.board > g").GetAttribute("transform") ?? string.Empty;

    private static bool IsGet(string call) => call.StartsWith("get", StringComparison.Ordinal);

    private static IEnumerable<string> Played(PageContext page) =>
        page.JSInterop.Invocations["zaturnava.play"].SelectMany(call => call.Arguments.Select(sound => (string)sound!));

    /// <summary>Black hiring Yellow's Horse 9, its prisoner.</summary>
    private static ActionDto Hire() =>
        new("hire", ImmutableSortedDictionary<string, string>.Empty.Add(ActionArguments.Actor, "0").Add("piece", "9"))
        {
            Label = "Hire Yellow's Horse, your prisoner, for 4 points: it becomes yours",
            Coming = new PrisonerDto(9, "horse", "Horse", 1),
        };

    /// <summary>The button choosing a piece to bring onto the board.</summary>
    private const string ComingPiece = ".coming button.prisoner";

    /// <summary>Black to move, whose Boat, held by Yellow, may escape to cell 2, or 3, taking Yellow's Pawn.</summary>
    private void Escapable() =>
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [.. FakeGameServer.SeatZeroToMove.Pieces, new PieceDto(1, "pawn", "Pawn", 1, 3)],
            LegalActions = [FakeGameServer.Escape(2), FakeGameServer.Escape(3), FakeGameServer.Pass],
        };

    private IRenderedComponent<Table> Render(Seating seating) =>
        this._page.Render<Table>(parameters => parameters.Add(x => x.Seating, seating));

    [Fact]
    public void Shown_WhenThePageIsShownAgain_LooksAtTheGameAtOnce()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        _ = table.InvokeAsync(table.Instance.Shown);

        // Assert
        table.WaitForAssertion(() => Assert.Equal(2, this._page.Server.Calls.Count(IsGet)));
    }

    [Fact]
    public async Task Shown_WhenTheGameIsOver_LooksNoMore()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = null,
            Outcome = new OutcomeDto([1], "one-team-left", "Yellow won: only one team has pieces left."),
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        await table.InvokeAsync(table.Instance.Shown);
        await Task.Delay(TimeSpan.FromMilliseconds(100), Xunit.TestContext.Current.CancellationToken);

        // Assert
        _ = Assert.Single(this._page.Server.Calls);
    }

    [Fact]
    public async Task Shown_WhenTheGameCouldNotBeSeen_WaitsAsBefore()
    {
        // Arrange
        this._page.Server.Failure = new HttpRequestException("The server is asleep.");
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        await table.InvokeAsync(table.Instance.Shown);
        await Task.Delay(TimeSpan.FromMilliseconds(100), Xunit.TestContext.Current.CancellationToken);

        // Assert
        _ = Assert.Single(this._page.Server.Calls);
    }

    [Fact]
    public void Render_WhenShown_AsksToBeToldWhenThePageIsShownAgain()
    {
        // Arrange - nothing beyond the game

        // Act
        _ = this.Render(SeatZero);

        // Assert
        _ = Assert.Single(this._page.JSInterop.Invocations["zaturnava.watch"]);
    }

    [Fact]
    public void Status_WhenTheGameHasEnded_TellsHow()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = null,
            Outcome = new OutcomeDto([1], "one-team-left", "Yellow won: only one team has pieces left."),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal("Yellow won: only one team has pieces left.", table.Find("p.status").TextContent);
    }

    [Theory]
    [InlineData(0, false, "Answer Random (Yellow)'s offer.")]
    [InlineData(1, false, "Random (Yellow) is answering Black's offer.")]
    [InlineData(0, true, "Your turn is over: offer prisoners back, or be done.")]
    [InlineData(1, true, "Random (Yellow)'s turn is over: they may still offer prisoners back.")]
    public void Status_WhenOnlyRansomsAreBeingDealtWith_SaysSo(int deciding, bool isTurnOver, string expected)
    {
        // Arrange
        OfferDto offer = new(1 - deciding, deciding, [], []);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = deciding,
            Offer = isTurnOver ? null : offer,
            IsTurnOver = isTurnOver,
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(expected, table.Find("p.status").TextContent);
    }

    [Theory]
    [InlineData(
        true,
        "Yellow's Raja holds your throne, so you cannot move before rolling: you must roll, then move first; "
            + "Yellow moves second.",
        1
    )]
    [InlineData(false, "Yellow's Raja holds your throne: you move first; Yellow moves second.", 0)]
    public void Status_WhenAnEnemyLeaderHoldsTheirThrone_SaysWhoMovesAndUrgesARoll(
        bool mayRoll,
        string expected,
        int urged
    )
    {
        // Arrange - Yellow's Raja on cell 2, Black's throne
        ActionDto roll = new("roll", ImmutableSortedDictionary<string, string>.Empty.Add(ActionArguments.Actor, "0"));
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Cells = view.Cells.SetItem(2, view.Cells[2] with { Throne = 0 }),
            Pieces = [new PieceDto(0, "raja", "Raja", 1, 2)],
            LegalActions = mayRoll ? [roll] : [FakeGameServer.Pass],
            ThroneHeldBy = 1,
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (expected, urged),
            (table.Find("p.status").TextContent, table.FindAll(".actions button.urged").Count)
        );
    }

    [Theory]
    [InlineData("tafl-escape", "6", "", "Use as dice", "6,")]
    [InlineData("tafl-escape", "", "", "Roll the dice", "")]
    [InlineData("tafl-escape", "x", "3", "Use as dice", ",3")]
    [InlineData(null, null, null, "Roll the dice", "")]
    public void Roll_WhenFacesAreTypedInAScenario_UsesThemAsTheDice(
        string? scenario,
        string? first,
        string? second,
        string label,
        string expected
    )
    {
        // Arrange - the user's request of 2026-11-19: in a scenario, to "roll" a double 6, say, to test a return
        ActionDto roll = new("roll", ImmutableSortedDictionary<string, string>.Empty.Add(ActionArguments.Actor, "0"))
        {
            Label = "Roll the dice",
        };
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { LegalActions = [roll], Scenario = scenario };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        int dice = table.FindAll("input.faked-die").Count;
        if (first is not null)
        {
            table.FindAll("input.faked-die")[0].Input(first);
            table.FindAll("input.faked-die")[1].Input(second!);
        }

        // Act
        string shown = table.Find(".actions button.primary").TextContent.Trim();
        table.Find(".actions button.primary").Click();

        // Assert - and the faces cleared for the next roll
        ImmutableList<int?>? faked = this._page.Server.Submitted?.Action.Faked;
        Assert.Equal(
            (scenario is null ? 0 : 2, label, expected, 0),
            (
                dice,
                shown,
                faked is null ? string.Empty : string.Join(',', faked),
                table.FindAll("input.faked-die").Count(die => die.GetAttribute("value") is { Length: > 0 })
            )
        );
    }

    [Fact]
    public void Status_WhenAnEnemyLeaderHoldsTheThroneOfTheAllyThePlayerActsFor_SaysWhose()
    {
        // Arrange - Black plays Green's turn; Yellow's Raja on cell 2, Green's throne
        ActionDto roll = new("roll", ImmutableSortedDictionary<string, string>.Empty.Add(ActionArguments.Actor, "0"));
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            ActingFor = 2,
            Cells = view.Cells.SetItem(2, view.Cells[2] with { Throne = 2 }),
            Pieces = [new PieceDto(0, "raja", "Raja", 1, 2)],
            Seats = [.. view.Seats, new SeatDto(2, "Green", 0, 0, "bot", "Midas", [])],
            LegalActions = [roll],
            ThroneHeldBy = 1,
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.StartsWith(
            "Yellow's Raja holds Green's throne",
            table.Find("p.status").TextContent,
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData(0, "Your Pawn is going home: choose a marked square for it.")]
    [InlineData(1, "Random (Yellow) is choosing where their Pawn goes home.")]
    public void Status_WhenAPieceGoingHomeWaitsOnWhereItGoes_SaysWhoChooses(int deciding, string expected)
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = deciding,
            Returning = new PrisonerDto(4, "pawn", "Pawn", deciding),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(expected, table.Find("p.status").TextContent);
    }

    [Theory]
    [InlineData(0, 1, "Your move, for Yellow.")]
    [InlineData(1, 0, "Random (Yellow) to move, for Black.")]
    public void Status_WhenOneSeatMovesForAnother_SaysForWhom(int deciding, int actingFor, string expected)
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = deciding, ActingFor = actingFor };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(expected, table.Find("p.status").TextContent);
    }

    [Fact]
    public void Board_WhenDrawn_NamesEachCellAndDrawsTheRajaAndBoatAsShapes()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [.. FakeGameServer.SeatZeroToMove.Pieces, new PieceDto(1, "boat", "Boat", 1, 3)],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("c0,c1,c2,c3", 2, 0),
            (
                string.Join(",", table.FindAll("g.cell-name text").Select(name => name.TextContent)),
                table.FindAll("svg.board g.piece path").Count,
                table.FindAll("svg.board g.piece text").Count
            )
        );
    }

    [Fact]
    public void Board_WhenPiecesAreMarkedBySymbol_DrawsEachWithItsClassAndLettersBeneath()
    {
        // Arrange - a Camel, its own shape; a Xiangqi Cannon sharing its; a Dragon King, a glyph with wings round it;
        // a Pawn of no class told
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces =
            [
                new PieceDto(1, "camel", "Camel", 1, 0) { Mark = Marked("camel", string.Empty, "cavalry") },
                new PieceDto(2, "xiangqi-cannon", "Cannon", 1, 1) { Mark = Marked("cannon", "X", "artillery") },
                new PieceDto(3, "dragon-king", "Dragon King", 0, 2) { Mark = Marked("dragon-king", "DK", "leader") },
                new PieceDto(4, "western-pawn", "Pawn (Western)", 0, 3) { Mark = new PieceMarkDto("pawn", "W") },
            ],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        ImmutableList<string> classes =
        [
            .. table.FindAll("svg.board g.piece path.class-emblem").Select(path => path.GetAttribute("transform")!),
        ];
        Assert.Equal(
            ("X,DK,W", 2, 6, 3, true, true),
            (
                string.Join(",", table.FindAll("svg.board g.piece text.letters").Select(text => text.TextContent)),
                table.FindAll("svg.board g.piece text.symbol").Count,
                table.FindAll("svg.board g.piece path").Count,
                classes.Count,
                classes[0].EndsWith(PieceStyle.ClassPlacementBeside(string.Empty), StringComparison.Ordinal),
                classes[1].EndsWith(PieceStyle.ClassPlacementBeside("X"), StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void Board_WhenThePiecesAreTheWitnesssKin_DrawsEachAsThePieceItMovesAsWithAnEyeOverIt()
    {
        // Arrange - a Preacher, a Queen with the eye; a Herald, a cannon with it; and as a prisoner, a Pilgrim, a
        // Knight with it (the user, 2026-12-26: the small eye was "too close to the border and too small to see
        // clearly")
        ImmutableList<SeatDto> seats = FakeGameServer.SeatZeroToMove.Seats;
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces =
            [
                new PieceDto(1, "preacher", "Preacher", 1, 0) { Mark = Marked("radiant-eye", "", "heavy") },
                new PieceDto(2, "herald", "Herald", 0, 2) { Mark = Marked("cannon-eye", "", "artillery") },
            ],
            Seats = seats.SetItem(
                0,
                seats[0] with
                {
                    Prisoners =
                    [
                        new PrisonerDto(9, "pilgrim", "Pilgrim", 1) { Mark = Marked("leaping-eye", "", "cavalry") },
                    ],
                }
            ),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        AngleSharp.Dom.IElement held = table.FindAll("li.seat")[0];
        Assert.Equal(
            (2, 2, 1, 1),
            (
                table.FindAll("svg.board g.piece path.eye-badge").Count,
                table.FindAll("svg.board g.piece path.eye-pupil").Count,
                held.QuerySelectorAll("svg path.eye-badge").Length,
                held.QuerySelectorAll("svg path.eye-pupil").Length
            )
        );
    }

    [Fact]
    public void Board_WhenAPieceIsMarkedBySymbolNotKnownHere_DrawsNoneButItsLetters()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [new PieceDto(2, "wizard", "Wizard", 0, 2) { Mark = Marked("wizard", "Wz", "sorcery") }],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("Wz", 0),
            (
                string.Join(",", table.FindAll("svg.board g.piece text").Select(text => text.TextContent)),
                table.FindAll("svg.board g.piece path").Count
            )
        );
    }

    [Fact]
    public void Seats_WhenTheyHoldPrisonersMarkedBySymbol_ShowEachByItsMark()
    {
        // Arrange
        ImmutableList<SeatDto> seats = FakeGameServer.SeatZeroToMove.Seats;
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats = seats.SetItem(
                0,
                seats[0] with
                {
                    Prisoners =
                    [
                        new PrisonerDto(9, "camel", "Camel", 1) { Mark = Marked("camel", "", "cavalry") },
                        new PrisonerDto(8, "chancellor", "Chancellor", 1) { Mark = Marked("chancellor", "", "heavy") },
                        new PrisonerDto(7, "western-pawn", "Pawn", 1) { Mark = new PieceMarkDto("pawn", "W") },
                        new PrisonerDto(6, "wizard", "Wizard", 1) { Mark = Marked("wizard", "Wz", "sorcery") },
                    ],
                }
            ),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        AngleSharp.Dom.IElement held = table.FindAll("li.seat")[0];
        Assert.Equal(
            ("W,Wz", 2, 4),
            (
                string.Join(",", held.QuerySelectorAll("svg text.letters").Select(text => text.TextContent)),
                held.QuerySelectorAll("svg text.symbol").Length,
                held.QuerySelectorAll("svg path").Length
            )
        );
    }

    /// <summary>A piece marked by <paramref name="symbol"/>, any <paramref name="letters"/>, and its class.</summary>
    private static PieceMarkDto Marked(string symbol, string letters, string pieceClass) =>
        new(symbol, letters) { Class = pieceClass };

    [Fact]
    public void Seats_WhenSeated_GroupsThemByTeamWithItsTotalTheirOwnTeamFirst()
    {
        // Arrange - Black (0) and Green (3) against Yellow (5) and Red (2); the player is Yellow
        ImmutableList<SeatDto> seats = FakeGameServer.SeatZeroToMove.Seats;
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats =
            [
                .. seats,
                new SeatDto(2, "Green", 0, 3, "bot", "Random", []),
                new SeatDto(3, "Red", 1, 2, "bot", "Random", []),
            ],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal(
            ["Yellow & Red 7 mine", "Black & Green 3 "],
            table.FindAll("section.team").Select(team =>
                $"{team.QuerySelector(".team-name")!.TextContent} {team.QuerySelector(".team-score")!.TextContent} "
                + (team.ClassList.Contains("mine") ? "mine" : string.Empty)
            )
        );
    }

    [Fact]
    public void Seats_WhenThePlayersSeatComesAfterTheirAllysInOrder_ListsTheirOwnFirst()
    {
        // Arrange - Yellow (1) and Red (3) against Black (0) and Green (2); the player is Red
        ImmutableList<SeatDto> seats = FakeGameServer.SeatZeroToMove.Seats;
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats =
            [
                .. seats,
                new SeatDto(2, "Green", 0, 3, "bot", "Random", []),
                new SeatDto(3, "Red", 1, 2, "bot", "Random", []),
            ],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(new Seating(FakeGameServer.GameId, new SeatClaim(3, "t")));

        // Assert - the player at the top left: their team first, their seat first in it
        Assert.Equal(
            ("Red & Yellow", "Red|Yellow|Black|Green"),
            (
                table.Find("section.team .team-name").TextContent,
                string.Join("|", table.FindAll("li.seat > .name").Select(name => name.TextContent))
            )
        );
    }

    [Fact]
    public void Seats_WhenTheyHoldPrisoners_ShowEachAsItsPiece()
    {
        // Arrange
        ImmutableList<SeatDto> seats = FakeGameServer.SeatZeroToMove.Seats;
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats = seats.SetItem(0, seats[0] with { Prisoners = [new PrisonerDto(9, "pawn", "Pawn", 1)] }),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("piece-icon piece seat-1", "♟︎", "piece-icon piece seat-0", 1),
            (
                table.FindAll("li.seat")[0].QuerySelector("svg")?.GetAttribute("class"),
                table.FindAll("li.seat")[0].QuerySelector("svg text")?.TextContent,
                table.FindAll("li.seat")[1].QuerySelector("svg")?.GetAttribute("class"),
                table.FindAll("li.seat")[1].QuerySelectorAll("svg path").Length
            )
        );
    }

    [Fact]
    public void Offer_WhenThePlayerHoldsTheirOwnPieces_ReleasesAllThatMayGoBackGreyingTheRestWithNothingToAskFor()
    {
        // Arrange - Black holds its own Boat 12, and its own Pawn 13, taken too lately to go back yet
        GameViewDto ransoms = Ransoms();
        SeatDto black = ransoms.Seats[0];
        this._page.Server.View = ransoms with
        {
            Seats = ransoms.Seats.SetItem(
                0,
                black with
                {
                    Prisoners =
                    [
                        .. black.Prisoners,
                        new PrisonerDto(12, "boat", "Boat", 0),
                        new PrisonerDto(13, "pawn", "Pawn", 0) { MayGoBack = false },
                    ],
                }
            ),
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        AngleSharp.Dom.IElement mine = table.FindAll(".ransom-to")[0];

        // Act
        string offered =
            $"{mine.QuerySelector(".name")!.TextContent} {mine.QuerySelectorAll("button.prisoner").Length}";
        AngleSharp.Dom.IElement waiting = mine.QuerySelector("button.prisoner.waiting")!;
        string greyed = $"{waiting.GetAttribute("title")} {waiting.HasAttribute("disabled")}";
        int hints = table.FindAll("p.under-investigation").Count;
        mine.QuerySelector("button.all")!.Click();
        int askable = table.FindAll(".ransom-ask").Count;
        table.Find("button.offer").Click();
        (string kind, string receiver, string given, _) = Offered(this._page.Server);

        // Assert
        Assert.Equal(
            ("To yourself: 2", "Pawn: loyalty under investigation True", 1, 0),
            (offered, greyed, hints, askable)
        );
        Assert.Equal(("offer", "0", "12"), (kind, receiver, given));
    }

    [Fact]
    public void Offer_WhenOfferingAnAllyItsPieces_MayAskForThoseOfTheirsGreyingThoseThatMayNotGoBack()
    {
        // Arrange - Black holds Green's Horse 12; Green holds Black's Boat 13, and its Pawn 14, taken too lately
        GameViewDto ransoms = Ransoms();
        this._page.Server.View = ransoms with
        {
            Seats = ransoms.Seats
                .SetItem(0, ransoms.Seats[0] with { Prisoners = [new PrisonerDto(12, "horse", "Horse", 2)] })
                .SetItem(
                    2,
                    ransoms.Seats[2] with
                    {
                        Prisoners =
                        [
                            new PrisonerDto(13, "boat", "Boat", 0),
                            new PrisonerDto(14, "pawn", "Pawn", 0) { MayGoBack = false },
                        ],
                    }
                ),
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find(".ransom-to button.prisoner").Click();

        // Assert
        Assert.Equal(
            ("prisoner|prisoner waiting", 1),
            (
                string.Join("|", table.FindAll(".ransom-ask button.prisoner").Select(button => button.ClassName)),
                table.FindAll("p.under-investigation").Count
            )
        );
    }

    [Fact]
    public void Offer_WhenPrisonersAreChosenToGiveAndToAskFor_SubmitsThatOffer()
    {
        // Arrange
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!.Click();
        table.Find(".ransom-ask button.prisoner").Click();
        table.Find("button.offer").Click();

        // Assert
        Assert.Equal(("offer", "1", "9", "7"), Offered(this._page.Server));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Click_WhenAPrisonerIsChosenToGiveOrAskFor_ShowsItsCard(bool isAsked, bool wasAPieceLookedAt)
    {
        // Arrange - piece cards on (playtest 2026-11-15, J2); perhaps a piece on the board looked at first, as the one
        // just moved is (2026-11-19, T3)
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        if (wasAPieceLookedAt)
        {
            table.Find("svg.board rect[data-cell='0']").Click();
        }

        AngleSharp.Dom.IElement given = table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!;
        string expected = (isAsked ? null : given.GetAttribute("title")) ?? string.Empty;
        given.Click();

        // Act
        if (isAsked)
        {
            AngleSharp.Dom.IElement asked = table.Find(".ransom-ask button.prisoner");
            expected = asked.GetAttribute("title") ?? string.Empty;
            asked.Click();
        }

        // Assert
        Assert.Equal(expected, table.Find("aside.piece-card h2").TextContent);
    }

    [Fact]
    public void Offer_WhenAllOfASeatsPrisonersAreChosen_GivesThemAllBack()
    {
        // Arrange
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!.Click();

        // Act
        table.FindAll(".ransom-to")[0].QuerySelector("button.all")!.Click();
        string label = table.Find("button.offer").TextContent.Trim();
        table.Find("button.offer").Click();

        // Assert
        Assert.Equal(("Give them back", ("offer", "1", "9,10", string.Empty)), (label, Offered(this._page.Server)));
    }

    [Fact]
    public void Offer_WhenAnotherSeatsPrisonerIsChosen_StartsAfresh()
    {
        // Arrange
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!.Click();
        table.Find(".ransom-ask button.prisoner").Click();

        // Act
        table.FindAll(".ransom-to")[1].QuerySelector("button.all")!.Click();
        table.Find("button.offer").Click();

        // Assert
        Assert.Equal(("offer", "3", "11", string.Empty), Offered(this._page.Server));
    }

    [Fact]
    public void Offer_WhenItsOnlyPrisonerIsChosenAgain_CannotBeMade()
    {
        // Arrange
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll(".ransom-to")[1].QuerySelector("button.prisoner")!.Click();

        // Act
        table.FindAll(".ransom-to")[1].QuerySelector("button.prisoner")!.Click();

        // Assert
        Assert.True(table.Find("button.offer").HasAttribute("disabled"));
    }

    [Fact]
    public void Offer_WhenTheSameOfferIsMadeAgainThisTurn_SaysItWasDeclinedWithoutSendingIt()
    {
        // Arrange - the server would refuse anything more it is sent
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!.Click();
        table.Find("button.offer").Click();
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Illegal, "Sent again.");

        // Act
        table.Find("button.offer").Click();

        // Assert
        Assert.Equal("Random (Yellow) declined that offer already!", table.Find("p.problem").TextContent);
    }

    [Fact]
    public void Offer_WhenTheServerCannotBeReached_MayBeMadeAgain()
    {
        // Arrange
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!.Click();
        this._page.Server.Failure = new HttpRequestException("unreachable");
        table.Find("button.offer").Click();

        // Act
        table.Find("button.offer").Click();

        // Assert
        Assert.Equal(
            (0, ("offer", "1", "9", string.Empty)),
            (table.FindAll("p.problem").Count, Offered(this._page.Server))
        );
    }

    [Fact]
    public void Poll_WhenTheOfferIsDeclined_SaysSoAsTheDecisionComesBack()
    {
        // Arrange - Black offered; Yellow answers
        using PageContext page = new(TimeSpan.FromMilliseconds(200));
        page.Server.View = Ransoms() with { Version = 2, DecidingSeat = 1, MayOffer = false };
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));

        // Act
        page.Server.View = Ransoms() with
        {
            Version = 3,
            Log = [new EventDto(4, EventDto.Declined, 1, "Yellow declined Black's offer.", null, null)],
        };

        // Assert
        table.WaitForAssertion(() =>
            Assert.Contains("declined", table.Find("p.notice").TextContent, StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Offer_WhenANewTurnHasBegun_MayBeMadeAgain()
    {
        // Arrange - an offer made, then a turn passes
        this._page.Server.View = Ransoms();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!.Click();
        table.Find("button.offer").Click();
        this._page.Server.View = Ransoms() with { Version = 9, TurnNumber = Ransoms().TurnNumber + 4 };
        table.FindAll("button.action").First(button => !button.ClassList.Contains("offer")).Click();
        table.FindAll(".ransom-to")[0].QuerySelector("button.prisoner")!.Click();

        // Act
        table.Find("button.offer").Click();

        // Assert
        Assert.Equal(
            (0, ("offer", "1", "9", string.Empty)),
            (table.FindAll("p.problem").Count, Offered(this._page.Server))
        );
    }

    [Theory]
    [InlineData(false, "Black offers Random (Yellow) Yellow's Pawn back, as a gift.")]
    [InlineData(true, "Black offers Random (Yellow) Yellow's Pawn back, for Black's Boat.")]
    public void Render_WhenAnOfferWaitsOnItsAnswer_SaysWhatIsOfferedAndHowLongIsLeft(bool isAsking, string expected)
    {
        // Arrange
        GameViewDto ransoms = Ransoms();
        ImmutableList<PrisonerDto> asked = isAsking ? [ransoms.Seats[1].Prisoners[0]] : [];
        this._page.Server.View = ransoms with
        {
            DecidingSeat = 1,
            MayOffer = false,
            Offer = new OfferDto(0, 1, [ransoms.Seats[0].Prisoners[0]], asked),
            SecondsLeft = 30,
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (expected, "30 s left"),
            (table.Find("p.offer").TextContent, table.Find("p.countdown").TextContent)
        );
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void EndGame_WhenTheSeatMayProposeEndingTheGame_IsOffered(bool isSeated, bool mayPropose, int expected)
    {
        // Arrange
        this._page.Server.View = Proposable(mayPropose);

        // Act
        IRenderedComponent<Table> table = this.Render(isSeated ? SeatZero : Seating.Watching(FakeGameServer.GameId));

        // Assert
        Assert.Equal(expected, table.FindAll("button.end-game").Count);
    }

    [Theory]
    [InlineData(0, "Concede Defeat", "end-game defeat", "--certainty: 0%", "Concede Defeat?")]
    [InlineData(5, "Propose Draw", "end-game draw", "--certainty: 0%", "Propose Draw?")]
    [InlineData(100, "Declare Victory", "end-game victory sure", "--certainty: 100%", "Declare Victory?")]
    public void EndGame_ByHowTheGameWouldEndNow_SaysSoAndIsColouredAsSureAsThatIs(
        int blackScore,
        string label,
        string classes,
        string style,
        string asked
    )
    {
        // Arrange - Yellow has 5 points and no pieces; Black's Raja is worth 20: behind, Black is the stronger still
        GameViewDto proposable = Proposable(mayPropose: true);
        this._page.Server.View = proposable with
        {
            Seats = proposable.Seats.SetItem(0, proposable.Seats[0] with { Score = blackScore }),
            Kinds = [new PieceKindDto("raja", "Raja", 20)],
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        string shown = string.Join(
            "|",
            table.Find("button.end-game").TextContent.Trim(),
            table.Find("button.end-game").ClassName,
            table.Find("button.end-game").GetAttribute("style")
        );

        // Act
        table.Find("button.end-game").Click();

        // Assert
        Assert.Equal(
            (string.Join("|", label, classes, style), asked),
            (shown, table.Find(".dialog h2").TextContent)
        );
    }

    [Fact]
    public void EndGame_WhenClicked_ShowsWaitingInYellowAsTheChoiceToMake()
    {
        // Arrange
        this._page.Server.View = Proposable(mayPropose: true);
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.end-game").Click();

        // Assert - waiting is yellow, as the choice to make
        Assert.Equal(
            ["wait"],
            table.FindAll(".dialog .actions button.primary").Select(button => button.ClassList.ElementAt(1))
        );
    }

    [Theory]
    [InlineData("wait", "false")]
    [InlineData("resign", "true")]
    public void EndGame_WhenChosenHowToWait_ProposesEndingTheGameSo(string choice, string resigns)
    {
        // Arrange
        this._page.Server.View = Proposable(mayPropose: true);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("button.end-game").Click();

        // Act
        table.Find($".dialog button.{choice}").Click();

        // Assert
        ActionDto? submitted = this._page.Server.Submitted?.Action;
        Assert.Equal(
            ("propose-end", "0", resigns, 0),
            (
                submitted?.Kind,
                submitted?.Arguments[ActionArguments.Actor],
                submitted?.Arguments[EndProposalDto.ResignsArgument],
                table.FindAll(".dialog").Count
            )
        );
    }

    [Fact]
    public void Poll_WhenAnotherProposesWhileThePlayerChoosesHowToPropose_PutsThePlayersChoiceAway()
    {
        // Arrange - the user's report of 2026-11-29: a click meant for a bot's proposal taken for their own
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        page.Server.View = Proposable(mayPropose: true);
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));
        table.Find("button.end-game").Click();

        // Act
        page.Server.View = Proposed(deciding: 0) with { Version = 9 };

        // Assert - asked to answer theirs, and no longer how to propose
        table.WaitForAssertion(() =>
            Assert.Equal(
                (0, 1),
                (table.FindAll(".dialog.proposing").Count, table.FindAll(".dialog.voting").Count)
            )
        );
    }

    [Fact]
    public void Rejoin_WhenTheSeatGaveUpItsTurns_IsOfferedInsteadOfEndingTheGameAndTakesThemBack()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                0,
                FakeGameServer.SeatZeroToMove.Seats[0] with { HasGivenUp = true, MayRejoin = true }
            ),
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        int ending = table.FindAll("button.end-game").Count;

        // Act
        table.Find("button.rejoin").Click();

        // Assert
        Assert.Equal(
            (0, "rejoin", "0"),
            (
                ending,
                this._page.Server.Submitted?.Action.Kind,
                this._page.Server.Submitted?.Action.Arguments[ActionArguments.Actor]
            )
        );
    }

    [Fact]
    public void Render_WhenTheVoteOnWaitingForAnotherIsOpen_LetsThePlayerStopWaitingAndSaysHowOthersStand()
    {
        // Arrange - Black is away; Yellow, the player, may vote
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Away = new AwayDto(0, true, [1], []) };
        IRenderedComponent<Table> table = this.Render(SeatOne);
        (string, string, string) shown = (
            table.Find(".away-vote p").TextContent,
            table.Find("button.keep-waiting").GetAttribute("aria-pressed")!,
            table.Find(".away-vote .hint").TextContent
        );

        // Act
        table.Find("button.stop-waiting").Click();

        // Assert
        Assert.Equal(
            (
                "Black is taking a long time. Keep waiting for them?",
                "true",
                "Stop waiting, and their turns pass, unplayed, until they come back; it takes all of you "
                    + "(0 of 1 so far). A bot playing for them instead takes their seat for the rest of the game."
            ),
            shown
        );
        Assert.Equal(
            ("vote-away", "0", "true"),
            (
                this._page.Server.Submitted?.Action.Kind,
                this._page.Server.Submitted?.Action.Arguments[AwayDto.AbsentArgument],
                this._page.Server.Submitted?.Action.Arguments[AwayDto.StopsArgument]
            )
        );
    }

    [Fact]
    public void Render_WhenAnotherThanTheSeatDecidingIsAway_AsksWhetherToWaitForThemOnTheirTurns()
    {
        // Arrange - Black missed its turns; Yellow, the player, decides, and may vote
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            DecidingSeat = 1,
            Away = new AwayDto(0, true, [1], []),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal("Black is away. Keep waiting for them on their turns?", table.Find(".away-vote p").TextContent);
    }

    [Theory]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 0)]
    public void Render_WhenThePlayerMayVoteOnWaiting_ShowsTheVoteOnceOpenOrWhileTheyWouldStop(
        bool isOpen,
        bool isStopping,
        int expected
    )
    {
        // Arrange
        AwayDto away = new(0, isOpen, [1], isStopping ? [1] : []);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Away = away };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal(expected, table.FindAll(".away-vote").Count);
    }

    [Theory]
    [InlineData(true, 1, 0, 1, "")]
    [InlineData(true, 0, 0, 1, "")]
    [InlineData(true, 0, 270.2, 0, "If they do not come back, you may have a bot play for them in 4 min 31 s.")]
    [InlineData(true, 0, 30, 0, "If they do not come back, you may have a bot play for them in 30 s.")]
    [InlineData(false, 1, 0, 0, "")]
    public void Render_WhenAPlayerIsAway_OffersABotForThemToTheFirstAtOnceAndToOthersAfterAWait(
        bool isOpen,
        int firstArrival,
        double secondsToWait,
        int buttons,
        string hint
    )
    {
        // Arrange
        AwayDto away = new(0, isOpen, [1], [1], firstArrival, secondsToWait);
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Away = away };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal(
            (buttons, hint),
            (
                table.FindAll("button.replace").Count,
                string.Concat(table.FindAll("p.replace-wait").Select(wait => wait.TextContent))
            )
        );
    }

    [Fact]
    public void Replace_WhenClicked_HasABotPlayForThePlayerAway()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Away = new AwayDto(0, true, [1], [], 1) };
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Act
        table.Find("button.replace").Click();

        // Assert
        Assert.Contains($"replace {FakeGameServer.GameId} {FakeGameServer.Token}", this._page.Server.Calls);
    }

    [Fact]
    public void Render_WhenThePlayerIsNotAmongTheVoters_ShowsNoVote()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Away = new AwayDto(0, true, [3], []) };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Empty(table.FindAll(".away-vote"));
    }

    [Fact]
    public void Render_WhenOnlyWatchingAVoteOnWaiting_ShowsNeitherTheVoteNorANotice()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Away = new AwayDto(0, true, [1], [1]) };

        // Act
        IRenderedComponent<Table> table = this.Render(Seating.Watching(FakeGameServer.GameId));

        // Assert
        Assert.Equal((0, 0), (table.FindAll(".away-vote").Count, table.FindAll(".away-notice").Count));
    }

    [Theory]
    [InlineData(2, true, false, "The others are playing on without you: you missed 2 turns in a row.", 1)]
    [InlineData(1, false, true, "The others are playing on without you: you missed 1 turn in a row.", 0)]
    [InlineData(1, false, false, "You are back: the others will wait for you again, unless you miss another turn.", 0)]
    [InlineData(0, false, false, "Random (Yellow) would stop waiting for you.", 0)]
    [InlineData(0, true, true, "Random (Yellow) would stop waiting for you.", 0)]
    public void Render_WhenThePlayerIsAway_SaysWhatTheOthersDidAndOffersToRejoin(
        int missed,
        bool mayRejoin,
        bool hasGivenUp,
        string expected,
        int buttons
    )
    {
        // Arrange - Yellow would stop waiting for Black, the player
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Away = new AwayDto(0, true, [1], [1]),
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                0,
                FakeGameServer.SeatZeroToMove.Seats[0] with
                {
                    TurnsMissed = missed,
                    MayRejoin = mayRejoin,
                    HasGivenUp = hasGivenUp,
                }
            ),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (expected, buttons),
            (table.Find(".away-notice p").TextContent, table.FindAll(".away-notice button.rejoin.flashing").Count)
        );
    }

    [Fact]
    public void Rejoin_WhenTheFlashingButtonIsClicked_SaysThePlayerIsBack()
    {
        // Arrange
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                0,
                FakeGameServer.SeatZeroToMove.Seats[0] with { TurnsMissed = 1, MayRejoin = true }
            ),
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find("button.rejoin.flashing").Click();

        // Assert
        Assert.Equal(
            ("rejoin", 0),
            (this._page.Server.Submitted?.Action.Kind, table.FindAll(".end-area button.rejoin").Count)
        );
    }

    [Fact]
    public void Render_WhenTheSeatHasAChance_OffersItFlashingEvenOutOfTurn()
    {
        // Arrange
        this._page.Server.View = FaceOffChance();

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal("Face-off!", table.Find(".chances button.chance.flashing").TextContent.Trim());
    }

    [Fact]
    public void Chance_WhenClicked_TakesIt()
    {
        // Arrange
        this._page.Server.View = FaceOffChance();
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Act
        table.Find("button.chance").Click();

        // Assert
        Assert.Equal(
            ("face-off", 0),
            (this._page.Server.Submitted?.Action.Kind, table.FindAll("p.problem").Count)
        );
    }

    [Fact]
    public void Chance_WhenItHasGoneMeanwhile_SaysItIsTooLate()
    {
        // Arrange
        this._page.Server.View = FaceOffChance();
        IRenderedComponent<Table> table = this.Render(SeatOne);
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Illegal, "Not now.");

        // Act
        table.Find("button.chance").Click();

        // Assert
        Assert.Equal(
            "Too late, sorry: the two leaders no longer face each other.",
            table.Find("p.problem").TextContent
        );
    }

    [Fact]
    public void Chance_WhenThePieceToTakeInPassingHasGoneMeanwhile_SaysItIsTooLate()
    {
        // Arrange
        this._page.Server.View = FaceOffChance("move");
        IRenderedComponent<Table> table = this.Render(SeatOne);
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Illegal, "Not now.");

        // Act
        table.Find("button.chance").Click();

        // Assert
        Assert.Equal(
            "Too late, sorry: that piece can no longer be taken in passing.",
            table.Find("p.problem").TextContent
        );
    }

    /// <summary>Seat 0 to move, while seat 1 has a chance: a face-off, unless of another <paramref name="kind"/>.
    /// </summary>
    private static GameViewDto FaceOffChance(string kind = "face-off") =>
        FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                1,
                FakeGameServer.SeatZeroToMove.Seats[1] with
                {
                    Chances =
                    [
                        new ActionDto(
                            kind,
                            ImmutableSortedDictionary<string, string>.Empty.Add("caller", "3").Add("faced", "43")
                        )
                        {
                            Label = "Face-off!",
                        },
                    ],
                }
            ),
        };

    [Fact]
    public void Render_WhenNoOneWouldStopWaitingForTheAbsentPlayer_SaysNothingOfIt()
    {
        // Arrange - another seat is the one waited for
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { Away = new AwayDto(1, true, [0], [0]) };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Empty(table.FindAll(".away-notice"));
    }

    [Fact]
    public void EndGame_WhenCancelled_KeepsPlaying()
    {
        // Arrange
        this._page.Server.View = Proposable(mayPropose: true);
        IRenderedComponent<Table> table = this.Render(SeatZero);
        table.Find("button.end-game").Click();
        int asked = table.FindAll(".dialog").Count;

        // Act
        table.Find(".dialog button.cancel").Click();

        // Assert
        Assert.Equal((1, 0, null), (asked, table.FindAll(".dialog").Count, this._page.Server.Submitted));
    }

    [Fact]
    public void Render_WhenAskedWhetherToEndTheGame_AsksPlainlyWithTheTimeLeft()
    {
        // Arrange - Yellow, with 5 points, proposed, giving up its turns
        this._page.Server.View = Proposed(deciding: 0);

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert - Black, behind, is asked to accept defeat: the outcome said, not the scores to work it out from (the
        // user, 2026-11-27: "Just use a simple question like 'Accept Victory?'"), which the scoreboard shows anyway
        Assert.Equal(
            (
                "Accept Defeat?",
                "Random (Yellow) proposes ending the game.",
                "They have given up their remaining turns.",
                "60 s left; no answer keeps the game going.",
                "Random (Yellow) proposes ending the game: do you agree?"
            ),
            (
                table.Find(".dialog h2").TextContent,
                table.FindAll(".dialog p")[0].TextContent,
                table.FindAll(".dialog p")[1].TextContent,
                table.Find(".dialog .countdown").TextContent,
                table.Find("p.status").TextContent
            )
        );
        Assert.DoesNotContain(
            table.FindAll(".dialog p"),
            said => said.TextContent.Contains("Yellow 5", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Answer_WhenClicked_SubmitsIt()
    {
        // Arrange - Yellow waits for the answers, which no clock hurries: who proposed it, alone, said
        this._page.Server.View = Proposed(deciding: 0) with
        {
            Proposal = new EndProposalDto(1, Resigns: false),
            SecondsLeft = null,
        };
        IRenderedComponent<Table> table = this.Render(SeatZero);
        int said = table.FindAll(".dialog p").Count;

        // Act
        table.Find(".dialog button.answer").Click();

        // Assert
        Assert.Equal(
            ("answer-end", "true", 1),
            (this._page.Server.Submitted?.Action.Kind, this._page.Server.Submitted?.Action.Arguments["agrees"], said)
        );
    }

    [Theory]
    [InlineData(0, "Midas (Green)'s Horse, long in your kingdom, asks to join your army.")]
    [InlineData(1, "Midas (Green)'s Horse asks to join Black's army: waiting for their answer.")]
    public void Render_WhenAPieceAsksToBeNaturalized_TellsTheAllyAskedAndTheOthersWhoWaits(int seat, string status)
    {
        // Arrange - Green's Horse, long in Black's kingdom, asks to become Black's
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Seats = [.. view.Seats, new SeatDto(2, "Green", 0, 0, "bot", "Midas", [])],
            Petition = new PetitionDto(2, 3, "Horse"),
            LegalActions = [],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(seat == 0 ? SeatZero : SeatOne);

        // Assert
        Assert.Equal(status, table.Find("p.status").TextContent);
    }

    [Theory]
    [InlineData(0, "Midas (Green)'s Horse, long in your kingdom, would defect to you.")]
    [InlineData(1, "Midas (Green)'s Horse would defect to Black: waiting for their answer.")]
    public void Render_WhenAPieceWouldDefect_TellsTheEnemyAskedAndTheOthersWhoWaits(int seat, string status)
    {
        // Arrange - Green's Horse, long in Black's kingdom, would defect to Black
        GameViewDto view = FakeGameServer.SeatZeroToMove;
        this._page.Server.View = view with
        {
            Seats = [.. view.Seats, new SeatDto(2, "Green", 0, 0, "bot", "Midas", [])],
            Defection = new DefectionDto(2, 3, "Horse"),
            LegalActions = [],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(seat == 0 ? SeatZero : SeatOne);

        // Assert
        Assert.Equal(status, table.Find("p.status").TextContent);
    }

    [Fact]
    public void Render_WhenAnotherSeatIsAskedWhetherToEndTheGame_SaysWhoWithoutAsking()
    {
        // Arrange
        this._page.Server.View = Proposed(deciding: 0);

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal(
            ("Random (Yellow) proposes ending the game: waiting for Black.", 0, "resting on the lead"),
            (
                table.Find("p.status").TextContent,
                table.FindAll(".dialog").Count,
                table.Find(".seat .gave-up").TextContent
            )
        );
    }

    [Theory]
    [InlineData(0, "gave up")]
    [InlineData(5, "resting on the lead")]
    public void Render_WhenASeatHasGivenUpItsTurns_SaysWhetherItGaveUpOrRestsOnItsLead(int score, string expected)
    {
        // Arrange - Yellow gave up its turns, with this score; Black has none
        this._page.Server.View = Proposed(deciding: 0) with
        {
            Seats = Proposed(deciding: 0).Seats.SetItem(1, Proposed(deciding: 0).Seats[1] with { Score = score }),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal(expected, table.Find(".seat .gave-up").TextContent);
    }

    [Fact]
    public void Render_WhenASeatHasRetired_SaysSoInsteadOfThatItGaveUp()
    {
        // Arrange - Yellow retired, having given up its turns
        this._page.Server.View = Proposed(deciding: 0) with
        {
            Seats = Proposed(deciding: 0).Seats.SetItem(1, Proposed(deciding: 0).Seats[1] with { IsRetired = true }),
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatOne);

        // Assert
        Assert.Equal(("retired", 0), (table.Find(".seat .retired").TextContent, table.FindAll(".seat .gave-up").Count));
    }

    [Fact]
    public void Poll_WhenARequestFails_TriesAgain()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        FakeGameServer server = page.Server;
        server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = 1 };
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));

        // Act
        server.Failure = new HttpRequestException("Asleep.");

        // Assert
        table.WaitForAssertion(() =>
            Assert.True(server.Calls.Count(call => call.StartsWith("advance", StringComparison.Ordinal)) > 2)
        );
    }

    [Fact]
    public void Poll_WhenTimeIsUp_AdvancesTheGameForTheServerToDecide()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(10));
        FakeGameServer server = page.Server;
        server.View = FakeGameServer.SeatZeroToMove with { SecondsLeft = 0, Version = 4 };

        // Act
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));

        // Assert
        table.WaitForAssertion(() =>
            Assert.Contains($"advance {FakeGameServer.GameId} 4 as {FakeGameServer.Token}", server.Calls)
        );
    }

    [Fact]
    public async Task Poll_WhenThePlayersTimedTurnHasTimeLeft_OnlyCountsDown()
    {
        // Arrange
        await using PageContext page = new(TimeSpan.FromMilliseconds(10));
        page.Server.View = FakeGameServer.SeatZeroToMove with { SecondsLeft = 30 };
        _ = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));

        // Act
        await Task.Delay(TimeSpan.FromMilliseconds(150), Xunit.TestContext.Current.CancellationToken);

        // Assert
        _ = Assert.Single(page.Server.Calls);
    }

    [Fact]
    public void Render_WhenAPromotionIsDue_OffersEachPieceAndToPromoteLater()
    {
        // Arrange
        this._page.Server.View = Promotions() with { PromotionDue = 2 };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (
                "Promote Black's Pawn on c2 to:",
                "Black's Boat held by you|Green's Elephant held by Random (Yellow)|Yellow's Horse held by you",
                "Promote later"
            ),
            (
                table.Find(".promotion p.hint").TextContent,
                string.Join('|', table.FindAll(".promotion .choice").Select(Choice)),
                table.Find(".promotion button.later").TextContent.Trim()
            )
        );
    }

    [Fact]
    public void Render_WhenPiecesOfTwoEnemyArmiesMayBePromotedInto_ShowsEachArmyApartTheMostValuableFirst()
    {
        // Arrange - Black holds Red's Raja 12 and Horse 13, and Yellow's Horse 9, listed by worth
        GameViewDto promotions = Promotions();
        this._page.Server.View = promotions with
        {
            PromotionDue = 2,
            Seats =
            [
                promotions.Seats[0] with
                {
                    Prisoners =
                    [
                        new PrisonerDto(9, "horse", "Horse", 1),
                        new PrisonerDto(12, "raja", "Raja", 3),
                        new PrisonerDto(13, "horse", "Horse", 3),
                    ],
                },
                promotions.Seats[1] with { Prisoners = [] },
                promotions.Seats[2],
                new SeatDto(3, "Red", promotions.Seats[1].Team, 0, "open", null, []),
            ],
            LegalActions = [FakeGameServer.Pass, Promotion(12), Promotion(9), Promotion(13)],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ["Yellow's Horse", "Red's Raja|Red's Horse"],
            table.FindAll(".promotion-choices")
                .Select(army => string.Join('|', army.QuerySelectorAll(".name").Select(name => name.TextContent)))
        );
    }

    [Fact]
    public void Render_WhenAPieceMayBePromotedByItsOwnPromotion_ShowsThoseChoicesFirstEachByItsKindsName()
    {
        // Arrange - the Pawn may become a Queen, which the game tells of, or a Zebra, which it does not
        GameViewDto promotions = Promotions();
        this._page.Server.View = promotions with
        {
            PromotionDue = 2,
            Kinds = [new PieceKindDto("queen", "Queen (Western)", 9)],
            LegalActions = [.. promotions.LegalActions, OwnPromotion("queen"), OwnPromotion("zebra")],
        };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            ("Queen (Western) its own promotion|zebra its own promotion", 4),
            (
                string.Join('|', table.FindAll(".promotion-choices.own .choice").Select(Choice)),
                table.FindAll(".promotion-choices").Count
            )
        );
    }

    [Theory]
    [InlineData(true, "Queen (Western)")]
    [InlineData(false, "Boat")]
    public void About_WhenAPromotionChoiceIsAskedAboutWithCardsOff_ShowsItsCardUntilClosed(bool isOwn, string expected)
    {
        // Arrange - a promotion due; the Pawn may become a Queen, or a captured piece, a Boat first (J3)
        GameViewDto promotions = Promotions();
        this._page.Server.View = promotions with
        {
            PromotionDue = 2,
            Kinds = [new PieceKindDto("queen", "Queen (Western)", 9)],
            LegalActions = [.. promotions.LegalActions, OwnPromotion("queen")],
        };
        IRenderedComponent<Table> table = this._page.Render<Table>(parameters =>
            parameters.Add(x => x.Seating, SeatZero).Add(x => x.AreCardsShown, false)
        );

        // Act
        table.Find(isOwn ? ".promotion-choices.own button.about" : ".promotion-choices:not(.own) button.about").Click();
        string shown = table.Find("aside.piece-card h2").TextContent;
        table.Find("aside.piece-card button.close").Click();

        // Assert
        Assert.Equal(
            (expected, 0, (string?)null),
            (shown, table.FindAll("aside.piece-card").Count, this._page.Server.Submitted?.Action.Kind)
        );
    }

    [Fact]
    public void Render_WhenAPawnMayBePromoted_RingsItWithoutOpeningItsMenu()
    {
        // Arrange
        this._page.Server.View = Promotions();

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            (1, 0),
            (table.FindAll(".piece.promotable").Count, table.FindAll(".promotion").Count)
        );
    }

    [Fact]
    public void Render_WhenChessPiecesAreChosen_NamesAndDrawsThemSo()
    {
        // Arrange
        this._page.Server.View = Promotions() with { PromotionDue = 2 };

        // Act
        IRenderedComponent<Table> table = this._page.Render<Table>(
            parameters => parameters.Add(x => x.Seating, SeatZero).Add(x => x.Pieces, PieceSet.Chess)
        );

        // Assert
        Assert.Equal(
            ("Black's Boat|Green's Rook|Yellow's Knight", 1),
            (
                string.Join('|', table.FindAll(".promotion .choice .name").Select(name => name.TextContent)),
                table.FindAll(".promotion .choice path").Count
            )
        );
    }

    [Fact]
    public void Choice_WhenAPromotionIsDue_PromotesIntoTheChosenPiece()
    {
        // Arrange - the Pawn has just come to the far edge, so its choices are open
        this._page.Server.View = Promotions() with { PromotionDue = 2 };
        IRenderedComponent<Table> table = this._page.Render<Table>(
            parameters => parameters.Add(x => x.Seating, SeatZero).Add(x => x.Pieces, PieceSet.Chess)
        );

        // Act
        table.FindAll(".promotion button.choice")
            .First(choice => choice.TextContent.Contains("Green's Rook", StringComparison.Ordinal))
            .Click();

        // Assert
        Assert.Equal("8", this._page.Server.Submitted?.Action.Arguments[ActionArguments.Into]);
    }

    [Fact]
    public void Later_WhenAPromotionIsDue_Passes()
    {
        // Arrange
        this._page.Server.View = Promotions() with { PromotionDue = 2 };
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Act
        table.Find(".promotion button.later").Click();

        // Assert
        Assert.Equal("pass", this._page.Server.Submitted?.Action.Kind);
    }

    [Fact]
    public void Render_WhenAPromotionIsDue_SaysNoOtherPieceMovesUntilItIsAnsweredAndTheDiceWait()
    {
        // Arrange - the user's report faf04db0 (issue 666): a Chancellor could not be picked up with a Heavy die
        // left, as a piece's promotion was due first, and nothing said so
        this._page.Server.View = Promotions() with { PromotionDue = 2 };

        // Act
        IRenderedComponent<Table> table = this.Render(SeatZero);

        // Assert
        Assert.Equal(
            "Promote it or put it off before moving another piece: your dice left wait for you.",
            table.Find(".promotion .promotion-first").TextContent
        );
    }

    [Fact]
    public void Choice_WhenAPawnIsPickedUp_PromotesIt()
    {
        // Arrange
        this._page.Server.View = Promotions();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 2).Click();

        // Act
        table.FindAll(".promotion button.choice")[1].Click();

        // Assert
        Assert.Equal("8", this._page.Server.Submitted?.Action.Arguments[ActionArguments.Into]);
    }

    [Fact]
    public void Later_WhenAPawnIsPickedUp_PutsItDown()
    {
        // Arrange
        this._page.Server.View = Promotions();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 2).Click();

        // Act
        table.Find(".promotion button.later").Click();

        // Assert
        Assert.Equal((0, null), (table.FindAll(".promotion").Count, this._page.Server.Submitted));
    }

    [Fact]
    public void Later_WhenThePawnIsPickedUpAgain_AsksNotAgainTillPromotingNowIsAsked()
    {
        // Arrange - the user's report 73632bc5 (issue 869): "I've already told the game 'Promote later' for this Pawn.
        // I shouldn't need to tell it again."
        this._page.Server.View = Promotions();
        IRenderedComponent<Table> table = this.Render(SeatZero);
        Cell(table, 2).Click();
        table.Find(".promotion button.later").Click();
        Cell(table, 2).Click();
        Cell(table, 2).Click();
        int asked = table.FindAll(".promotion").Count;

        // Act
        table.FindAll("button.at-cell")
            .First(button => button.TextContent.Contains("Promote now", StringComparison.Ordinal))
            .Click();

        // Assert - not asked again, picked up; asked once promoting now is asked for
        Assert.Equal((0, 1), (asked, table.FindAll(".promotion").Count));
    }

    [Fact]
    public void Submit_WhenThePlayerLosesDiceTheyCannotUse_SaysSoUntilDismissed()
    {
        // Arrange
        IRenderedComponent<Table> table = this.Render(SeatZero);
        this._page.Server.View = Forfeited();
        table.Find("button.action").Click();
        string told = table.Find("p.notice").TextContent;

        // Act
        table.Find("p.notice button.dismiss").Click();

        // Assert
        Assert.Equal(
            (true, 0),
            (told.Contains("Black could move nothing", StringComparison.Ordinal), table.FindAll("p.notice").Count)
        );
    }

    [Fact]
    public void Poll_WhenAnAnswerIsOlderThanTheGameShown_KeepsTheLaterGameAndTakesTheNextOne()
    {
        // Arrange - Yellow to move at version 5 (report 2a1a0c54; the user, 2026-12-12: "I think on rare occasions
        // the page lags behind the game")
        using PageContext page = new(TimeSpan.FromMilliseconds(50));
        FakeGameServer server = page.Server;
        server.View = FakeGameServer.SeatZeroToMove with { Version = 5, DecidingSeat = 1 };
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));
        table.WaitForAssertion(() => Assert.NotEmpty(server.Calls));
        int asked = server.Calls.Count;

        // Act - an answer from before Yellow's turn, with the player to move, comes back; then the game goes on
        server.View = FakeGameServer.SeatZeroToMove with { Version = 4 };
        table.WaitForAssertion(() => Assert.True(server.Calls.Count >= asked + 2));
        int staleActions = table.FindAll("button.action").Count;
        server.View = FakeGameServer.SeatZeroToMove with { Version = 6 };

        // Assert
        table.WaitForAssertion(() => Assert.Equal(
            (0, true),
            (staleActions, table.FindAll("button.action").Count > 0)
        ));
    }

    [Fact]
    public void Poll_WhenThePlayersTurnComesRoundAgain_ForgetsTheDiceTheyLost()
    {
        // Arrange
        using PageContext page = new(TimeSpan.FromMilliseconds(200));
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));
        page.Server.View = Forfeited();
        table.Find("button.action").Click();
        int told = table.FindAll("p.notice").Count;

        // Act
        page.Server.View = FakeGameServer.SeatZeroToMove with { Version = 3 };

        // Assert
        table.WaitForAssertion(() => Assert.Equal((1, 0), (told, table.FindAll("p.notice").Count)));
    }

    [Fact]
    public void Poll_WhenThePlayerOnAnEnemysThroneLosesTheDiceLeftThem_SaysSo()
    {
        // Arrange - the user's report 2363c809 (2026-12-11): on Red's throne, Red's dice left over came to the user,
        // who could move nothing of Red's with them (here, the user on Yellow's throne, Yellow's 2 left over); "this
        // should show in my display similar to when I have rolled dice for myself and there are dice I can't use"
        using PageContext page = new(TimeSpan.FromMilliseconds(200));
        page.Server.View = FakeGameServer.SeatZeroToMove with { DecidingSeat = 1 };
        IRenderedComponent<Table> table = page.Render<Table>(parameters => parameters.Add(x => x.Seating, SeatZero));

        // Act - Yellow moved, and left the user a 2 it could not use
        page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Version = 3,
            DecidingSeat = 1,
            Log =
            [
                new EventDto(0, EventDto.Rolled, 1, "Yellow rolled 6 and 2.", null, null),
                new EventDto(
                    1,
                    EventDto.Forfeited,
                    0,
                    "Black could move nothing of Yellow's with 2, so lost it.",
                    null,
                    null
                ),
                new EventDto(2, EventDto.Passed, 1, "Yellow to play.", null, null),
            ],
        };

        // Assert
        table.WaitForAssertion(() =>
            Assert.Contains("of Yellow's with 2", table.Find("p.notice").TextContent, StringComparison.Ordinal)
        );
    }

    /// <summary>A piece of <paramref name="owner"/>'s escaping, let out by Yellow.</summary>
    private static EventDto RajaTaken(int owner) =>
        new(10 + owner, EventDto.Captured, 1 - owner, "A Raja was taken.", null, null, owner, IsLeader: true);

    private static EventDto Escaped(int owner) =>
        new(7 + owner, EventDto.Escaped, 1, "A piece escaped.", null, 9, owner);

    /// <summary>A Raja of <paramref name="owner"/>'s back on the board, escaped or ransomed home.</summary>
    private static EventDto RajaBack(string kind, int owner) =>
        new(20 + owner, kind, owner, "A Raja is back.", null, 9, owner, IsLeader: true);

    /// <summary>A command, or an empire, of <paramref name="seat"/>'s begun or over.</summary>
    private static EventDto Power(string kind, int seat, bool isOver) =>
        new(30 + seat, kind, seat, "Power shifted.", null, null, IsOver: isOver);

    /// <summary>Yellow, a bot, to move, once Black has lost the dice it rolled.</summary>
    private static GameViewDto Forfeited() =>
        FakeGameServer.SeatZeroToMove with
        {
            Version = 2,
            DecidingSeat = 1,
            Log =
            [
                new EventDto(0, EventDto.Rolled, 0, "Black rolled 1 (Boat).", null, null),
                new EventDto(1, EventDto.Forfeited, 0, "Black could move nothing with 1 (Boat).", null, null),
                new EventDto(2, EventDto.Passed, 0, "Yellow to play.", null, null),
            ],
        };

    private static (string Kind, string Receiver, string Given, string Asked) Offered(FakeGameServer server)
    {
        ActionDto action = server.Submitted!.Value.Action;
        return (action.Kind, action.Arguments["receiver"], action.Arguments["given"], action.Arguments["asked"]);
    }

    /// <summary>
    /// Black's turn, with its Pawn on c2 (cell 2) able to become Green's Elephant 8, which Yellow holds,
    /// or Black's Boat 7, which Black does.
    /// </summary>
    private static GameViewDto Promotions() =>
        FakeGameServer.SeatZeroToMove with
        {
            Pieces = [.. FakeGameServer.SeatZeroToMove.Pieces, new PieceDto(1, "pawn", "Pawn", 0, 2)],
            Seats =
            [
                FakeGameServer.SeatZeroToMove.Seats[0] with
                {
                    Prisoners = [new PrisonerDto(7, "boat", "Boat", 0), new PrisonerDto(9, "horse", "Horse", 1)],
                },
                FakeGameServer.SeatZeroToMove.Seats[1] with
                {
                    Prisoners = [new PrisonerDto(8, "elephant", "Elephant", 2)],
                },
                new SeatDto(2, "Green", 0, 0, "open", null, []),
            ],
            LegalActions =
            [
                FakeGameServer.Pass with { Label = "Promote later" },
                Promotion(9),
                Promotion(8),
                Promotion(7),
            ],
        };

    private static string Choice(AngleSharp.Dom.IElement choice) =>
        $"{choice.QuerySelector(".name")!.TextContent} {choice.QuerySelector(".holder")!.TextContent}";

    private static ActionDto Promotion(int into) =>
        new(
            "promote",
            ImmutableSortedDictionary<string, string>.Empty
                .Add(ActionArguments.Actor, "0")
                .Add(ActionArguments.Cell, "2")
                .Add(ActionArguments.Into, into.ToString(CultureInfo.InvariantCulture))
        );

    private static ActionDto OwnPromotion(string becomes) =>
        new(
            "promote-own",
            ImmutableSortedDictionary<string, string>.Empty
                .Add(ActionArguments.Actor, "0")
                .Add(ActionArguments.Cell, "2")
                .Add(ActionArguments.Becomes, becomes)
        );

    /// <summary>The game waiting for someone to take Yellow's seat, open, before it begins.</summary>
    private static GameViewDto WaitingForYellow() =>
        FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                1,
                FakeGameServer.SeatZeroToMove.Seats[1] with { Controller = "open", Bot = null, BotId = null }
            ),
            LegalActions = [],
        };

    private static GameViewDto InvitingYellow() =>
        FakeGameServer.SeatZeroToMove with
        {
            Seats = FakeGameServer.SeatZeroToMove.Seats.SetItem(
                1,
                FakeGameServer.SeatZeroToMove.Seats[1] with { Controller = "invited", Bot = null, BotId = null }
            ),
            LegalActions = [],
        };

    /// <summary>
    /// Black's turn, holding Yellow's Pawn 9 and Horse 10 and Red's Pawn 11; Yellow holds Black's Boat 7
    /// and Green's Elephant 8.
    /// </summary>
    private static GameViewDto Ransoms() =>
        FakeGameServer.SeatZeroToMove with
        {
            MayOffer = true,
            Seats =
            [
                new SeatDto(
                    0,
                    "Black",
                    0,
                    0,
                    "human",
                    null,
                    [
                        new PrisonerDto(9, "pawn", "Pawn", 1),
                        new PrisonerDto(10, "horse", "Horse", 1),
                        new PrisonerDto(11, "pawn", "Pawn", 3),
                    ]
                ),
                new SeatDto(
                    1,
                    "Yellow",
                    1,
                    5,
                    "bot",
                    "Random",
                    [new PrisonerDto(7, "boat", "Boat", 0), new PrisonerDto(8, "elephant", "Elephant", 2)]
                ),
                new SeatDto(2, "Green", 0, 0, "open", null, []),
                new SeatDto(3, "Red", 1, 0, "open", null, []),
            ],
        };
}
