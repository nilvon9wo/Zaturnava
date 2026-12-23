# Open questions

Every question waiting on the designer's answer, and only those: there are no others in the other documents.
When one is answered, the answer goes where it belongs (the rules, the specification, the roadmap, the code),
marked *Stated* there, and the question here is removed.

Nothing else goes here: no *Proposed* choices (they stand where they are written), no notes, no requests for
accounts or secrets (those are in the [backlog](backlog.md)), no reports. Anything to be built is in the
[backlog](backlog.md) or the [roadmap](grand/roadmap.md), and anything left to playtesting is marked so where it is
written.

Each question says what it asks, the choices, what is done until it is answered, and what answer is wanted.

## Q7. Othello pieces converting against an edge, and when surrounded

Report 4cbdd80b (2026-12-23): "Like Tafl and Checkers capturing pieces without moving, othello pieces also needs to be
able perform to perform conversions when a piece is against an edge or surrounded." The converters are the Evangelist
and its kin (a whole line) and the Witness (one piece a direction).

**Against an edge.** *Proposed*, as the Tafl edge (edition 36): the board's edge, or an empty corner cell, closes a
line as one of its player's pieces would, only for the converter that moves. So an Evangelist moving next to an unbroken
line of one enemy's pieces that runs to the edge converts the line, and a Witness converts a lone enemy between it and
the edge.

- (a) As proposed.
- (b) The edge closes for any piece of the player's closing on a converter, too.
- (c) A line along the edge only (as the shieldwall), not one running into it.

**Surrounded.** Which of the two "without moving" rules is meant?

- (a) As execution (edition 38): an enemy whose neighbours are all off the board or the player's converters (or, as
  the Checkers ring, any pieces of the team, so long as two are converters) may be converted, as the turn's action,
  by one of them; it uses a die, and is never automatic.
- (b) As complete encirclement (edition 43): after a move, every enemy in a region walled in by the team, at least
  half the wall converters, is converted at once.
- (c) Both.

Either way, leaders are never converted, as now, and a converted piece scores no one.

Until it is answered: nothing is built. Wanted: a letter for each.
