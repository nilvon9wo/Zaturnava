# Open questions

Every question waiting on the designer's answer, and only those: there are no others in the other documents.
When one is answered, the answer goes where it belongs (the rules, the specification, the roadmap, the code),
marked *Stated* there, and the question here is removed.

Nothing else goes here: no *Proposed* choices (they stand where they are written), no notes, no requests for
accounts or secrets (those are in the [backlog](backlog.md)), no reports. Anything to be built is in the
[backlog](backlog.md) or the [roadmap](grand/roadmap.md), and anything left to playtesting is marked so where it is
written.

Each question says what it asks, the choices, what is done until it is answered, and what answer is wanted.

## Q1. Renaming the background run

You asked (2026-12-25) for a better name than "overnight": "it is a perpetual background process which should be
both holding tournaments and training AI". The script cannot be renamed under the run that is reading it, so the
change waits for a restart that you make.

*Proposed*:

- `scripts/wsl-overnight.sh` becomes `scripts/wsl-background.sh`.
- `train-while-idle.cmd` becomes `run-in-background.cmd`.
- Its folder, `artifacts/overnight/`, stays where it is, with its control file, queue, Athena's rounds and the
  tournaments' games. Moving it would mean moving every game it keeps, and nothing under `artifacts/` is moved or
  deleted.

Until you answer, the names stay as they are.

Wanted: yes, or other names; whether the folder may be renamed too; and a time I may switch the scripts, after which
you restart the run once with the new command.

## Q2. Training more than Athena

You asked (2026-12-25) about "an important gap for training the other AI". *Found*:

- **Athena:** the background run trains her networks for every ruleset, and ships one only when it beats the one
  shipped. Only Chaturaji 2027 and the small board have ever shipped one, both on 2026-11-28. No network has shipped for
  the medium or the large board.
- **Pythia:** she judges by Athena's networks, so she gains whenever Athena does, and on the boards with no network she
  judges as Sage does.
- **Sage's learned weights:** the background run never retunes them. They were last tuned on 2026-12-03 with
  `scripts/wsl-train.sh --train`, by hand, and there are none for the large board. Sage, Tactician, Metis, every family
  bot, and Athena and Pythia wherever they have no network all play by them. Since then the rules have changed under
  them: conversion by the edge, the Witness, mercenaries hired, and the new pieces. This is the gap.

*Proposed*: a third step in each cycle, after Athena's rounds. For each ruleset:

1. Tune Sage's weights from the shipped ones, for a few rounds of `--train`.
2. Play the tuned weights against the shipped ones, in paired games, as Athena's rounds are judged.
3. Ship them only if they win clearly.

The ratings then measure every bot that plays by them anew. This changes the background script, so it waits for the
same restart as Q1.

Wanted: whether to add the step; and, if so, whether the tuned weights may ship by themselves, as Athena's networks
do, or only after you look at them.
