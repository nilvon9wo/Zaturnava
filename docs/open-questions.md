# Open questions

Every question waiting on the designer's answer, and only those: there are no others in the other documents.
When one is answered, the answer goes where it belongs (the rules, the specification, the roadmap, the code),
marked *Stated* there, and the question here is cut down to whatever is still open, or removed.

Choices marked *Proposed* elsewhere are decisions made without an answer; they stand as they are and need none.
They are marked only so that it is known which choices were the designer's and which were not, should one ever
need to change. None is a question in disguise: a choice that cannot stand without the designer's answer is
asked here instead (the ones that change play reviewed by the designer 2026-11-28, in [done.md](done.md)).
Anything to be built is in the [backlog](backlog.md) or the [roadmap](grand/roadmap.md), and anything left to
playtesting is marked so where it is written.

## Which lead did Green have when it took the Nightrider? (report 13a07656)

The designer, 2026-12-12, on Oberon taking Red's Nightrider rather than converting it: "We had a good margin ahead on
points. More manpower on the board would have been more useful." Replayed, just before Green's Courtier took on k11,
the scores stood as below. Black and Green are one team, Yellow and Red the other.

| Seat | Points |
|---|---|
| Black | 15 |
| Yellow | 17 |
| Green | 20 |
| Red | 34 |

So the game counted Black and Green 35 against Yellow and Red's 51, 16 behind. Was the margin meant counted another
way, such as Yellow's points with Black's while Black held Yellow's throne, or on another turn? A bot that values
pieces on the board above points only when well ahead must count "ahead" as the designer does.

## Where does a palace line from a knight's move off the throne step? (report 0382dcf8)

Report 0382dcf8 (game 1ca048e4, 2026-12-11): "My Guard on a2 is supposed to be able to follow the diagonal lines but
can't move into b1". The designer, 2026-12-12: "Not every throne is in the centre! ... The throne was in c1. I could
see the line going from a2 to c1 through b1". Black's palace was a1 to c3, its throne on c1. The line from a2 to c1
is a knight's move. It crosses column b exactly on the edge between b2 and b1, running just inside b2 and then just
inside b1. The specification (§5, *Stated*) says such a line "passes through two cells on the way, so it takes three
steps", so the game steps it a2 → b2 → b1 → c1: from a2 the Guard was offered b2 (which it also reaches orthogonally),
and b1 only from b2. The same section names a possible setting, counting only cells whose centres the line passes
through, which would make it one step, a2 → c1. Neither gives a2 → b1. Which should it be:

- as now, three steps, a2 → b2 → b1 → c1;
- two steps, a2 → b1 → c1, the line counted as passing through the cell nearer the throne where it runs along an edge;
- one step, a2 → c1?

