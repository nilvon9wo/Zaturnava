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

## Old editions and the games already played (2026-12-04)

The designer: "Why are tests connected to editions? There is no need to maintain old editions." Every game's first
action names the edition it was dealt in (0 to 16 so far), and replaying a game re-deals its armies from its seed by
that edition's rules. The leaderboard's recount of every past game (#505) replays them too. Removing the old
editions' code would make any game dealt before edition 16 replay with today's rules and dealing: different armies,
and moves that may then be illegal, so the game fails to load or recounts wrongly. The designer's own recent games
(0b62c823, 670d48b8) are edition 16, so they are safe.

Which is wanted?

1. Remove the old editions anyway; games dealt before edition 16 are dropped (or left to fail), as no one needs them.
2. Remove them after a migration that stores each old game's dealt armies in its first action, so it no longer needs
   the old dealing code; its moves are still replayed by today's rules, which may still refuse a few.
3. Keep the old editions' code. The tests stop naming editions: a quick game is dealt in the current one unless it
   says otherwise.
