# Open questions

Every question waiting on the designer's answer, and only those: there are no others in the other documents.
When one is answered, the answer goes where it belongs (the rules, the specification, the roadmap, the code),
marked *Stated* there, and the question here is removed.

Nothing else goes here: no *Proposed* choices (they stand where they are written), no notes, no requests for
accounts or secrets (those are in the [backlog](backlog.md)), no reports. Anything to be built is in the
[backlog](backlog.md) or the [roadmap](grand/roadmap.md), and anything left to playtesting is marked so where it is
written.

Each question says what it asks, the choices, what is done until it is answered, and what answer is wanted.

## Enemy leaders as targets (Grand Legions)

Should the bots value capturing an enemy leader by its price, or by what it does?

Report 28a6dc4b (#664, game 5b7ede7e, action 265): Green's Dragon Bishop (21) took Red's Western King (70) and was taken back. The King, which only steps, does far less than the Bishop. The bots count a leader taken at its price, which is also the points the capture scores, so the King was Green's best capture: +49 net, against −7 for a guarded Rook.

- **A. By its price (as now).** A leader taken is worth what it scores. The bots trade pieces for enemy leaders whenever the points favour it.
- **B. By what it does.** A leader taken counts for its moves and command, like any other piece, plus a share of its price. The bots would rather keep a strong piece than trade it for a weak leader, even at a loss in points.

The designer's answer on converting (report 13a07656, 2026-12-12: "a relatively powerful piece ... would have been more useful as part of our army"; backlog, "Converting rather than taking") leans to B for pieces won over; whether it holds for leaders taken is what is asked here.

Until answered: A. Wanted: A or B, and for B, roughly how much of the price should still count. The ruling of 2026-11-27, that enemy heavies come before enemy leaders, governs hunting in the endgame; does it also govern trades?

The same question for the bots' own pieces, made leaders by promotion. In game d4a0f510 (Grand Legions large), Metis, Green, twice promoted for the points:

| Report | Action | Promotion | Appraisal gained |
|---|---|---|---|
| 707125d4 (#559) | 136 | Field promotion on an enemy throne, to Silver General | 63 over passing |
| 10b85f79 (#560) | 248 | The user's Shogi Knight, to Gold General | 65 over passing |

In #560, the user: "If he ... left the Knight (Shogi) as a knight, I would have been able to use it to take the Chancellor ... it wouldn't be worth much when the guard takes him. Instead, he is a leader who has limited mobility and no support surrounded by enemies!" Under B, a promotion into a leader would count what the piece can still do there, and the leader's price as a target, not only the points banked. Every thinking bot (Sage, Tactician, Metis) makes both promotions today.
