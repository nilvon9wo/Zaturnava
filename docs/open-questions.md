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

The player out of a game when their leaders are gone is being thought over by the designer, and waits in the
[backlog](backlog.md).

## Reported moves that may not be blunders (2026-12-02)

Each was replayed from its game. May the issues be closed as below, or should the bots play otherwise?

| Issue | Report | Move | What the replay shows | Proposed |
| --- | --- | --- | --- | --- |
| #430 | 414532f8 | Pythia's Green Elephant b8→h8, beside Red's Raja | Red already threatened Black's Elephant (worth the same, 4), and Red takes one piece in its turn: one Elephant was going either way. Pythia's search also judged the move before its turn was passed; that is fixed (PR #454), but it still plays it. The user (2026-12-03): not clear where the Elephant was going; position matters, not points only. To replay again, with the moves before it, for what the move gave up in position | Open: to look into again |
| #434 | 8032be18 | Athena, moving Red's army, Elephant 31→7, beside Black's Elephant | The Red Pawn could not take Black's Elephant with dice 4 and 2. The move attacks Black's Elephant, and Red, moving before Black, could take it first or step away. Sage, Tactician and Pythia would have played 31→30; Athena counts on the human ally to see it. **Before the roll** (action 77), the Pawn could take Black's Elephant (14→5) as a deliberate move, as the user thought. Pythia takes it; Sage, Tactician and Athena roll. Sage's own figures: the sure capture is worth 26.4, and a roll 27.9 on average. That is because 5 rolls in 9 give a Pawn die anyway, with a second move besides, and doubles may let a piece escape (worth up to 33.4). The capture leaves the Pawn to Green's Elephant (exposure 3). The user (2026-12-03): relying on a human ally may be reasonable, but the move judged so wrong may have forced the user into something terrible, as has happened many times: to look for what the move left the user to do | Close: rolling was the better bet by Sage's reckoning; or should a bot take a sure capture over a roll that would most likely give it? |
| #436 | 1932c2e2 | Tactician's Black Dragon King 5→1, home, not 5→11, Red's throne (Grand Legions, small) | On Red's throne, it would have stood beside Red's Janggi Guard on 16, which could take it: taking the throne scores 10, but leaves the leader to be taken (exposure 88 against 11 at home). Tactician as it is now passes there instead of going home | Close: the throne was a trap |
