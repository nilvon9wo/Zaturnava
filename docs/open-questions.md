# Open questions

Every question waiting on the designer's answer, and only those: there are no others in the other documents.
When one is answered, the answer goes where it belongs (the rules, the specification, the roadmap, the code),
marked *Stated* there, and the question here is removed.

Nothing else goes here: no *Proposed* choices (they stand where they are written), no notes, no requests for
accounts or secrets (those are in the [backlog](backlog.md)), no reports. Anything to be built is in the
[backlog](backlog.md) or the [roadmap](grand/roadmap.md), and anything left to playtesting is marked so where it is
written.

Each question says what it asks, the choices, what is done until it is answered, and what answer is wanted.

## Q1. A name for taking a piece without moving (asked 2026-12-24)

Tafl and Checkers pieces take a hemmed-in enemy where it stands, moving nothing (issues #741, #742). The program
calls this an *execution*: the button reads "Execute Yellow's Horse on d4, hemmed in: no piece moves", the log
"Black's Horse on c3 executed Yellow's Pawn on d4", and the action bots send is `execute`. The designer, 2026-12-24:
"I'm doubtful 'execution' is the best word for this since we are taking captives, not killing them. They can still
ransom or be escaped and have a 'glorious' future in the game."

- **Choices:** (a) *seize*: "Seize Yellow's Horse on d4, hemmed in", "Black's Horse on c3 seized Yellow's Pawn on
  d4"; (b) *take captive*; (c) *capture in place*; (d) another word.
- **The action's name for bots:** renaming `execute` changes the public interface (MCP, UTCP, HTTP). Proposed: the
  new name, with `execute` still accepted, so no outside bot breaks.
- **Until answered:** the name stays *execute*.
- **Wanted:** the word, and whether `execute` should go on being accepted.
