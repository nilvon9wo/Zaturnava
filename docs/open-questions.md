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

A related case, report 13a07656 (#609, game 31b0e042, action 64): Green could take Red's Knightrider (12 points, now) or convert it with its Evangelist (a 12-point piece that fights for Green but scores nothing, and gives the enemy points if taken back). The bots rate taking it 9.46 and converting it 3.61, so they take. Under B, converting a strong piece would usually win.

Until answered: A. Wanted: A or B, and for B, roughly how much of the price should still count. The ruling of 2026-11-27, that enemy heavies come before enemy leaders, governs hunting in the endgame; does it also govern trades?
