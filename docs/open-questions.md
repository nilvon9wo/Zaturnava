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

## Telling a bot's owner of a penalty, through the service they signed in with

The user, 2026-12-12: owners told "through whichever services (such as GitHub) the bot's owners have used to
authenticate". What each sign-in service allows (as far as I know; not yet tried):

| Service | A private message from us? | What it would take |
|---|---|---|
| Discord | Yes, a direct message from a Zaturnava bot account | a Discord bot (free, no card); it can only message someone who shares a server with it, so owners would join a Zaturnava server |
| GitHub | No direct messages; issues and mentions are public | their email (the `user:email` scope), sent by email |
| Google | No messages | their email (the `email` scope), sent by email |
| itch.io | No messaging API | none found; only the notice they already see |

So every route but Discord's comes down to email, which needs a sending service. The ones with a free plan and no
card (e.g. Brevo, 300 a day; Resend, 100 a day) would sit in their own adapter project, as every vendor does. The
question: **may I (a) add the Discord direct message, (b) keep owners' sign-in email and send through a free email
service (which one?), both, or neither for now?** Until then, the bot is told by a header, and the owner sees every
penalty in their profile.

