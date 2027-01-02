namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Defection (the user, 2026-12-03): any piece, leaders too, that has ended <paramref name="Turns"/> of its own army's
/// turns in a row in one enemy's kingdom, taking nothing, may defect to that enemy; its own player has no say, but the
/// enemy may turn it away ("if he sees it as any sort of liability"), and then the count starts again, so that it may
/// not defect again for as long. A turn ended anywhere else, or a capture, starts the count again too. While a leader
/// stands on an enemy's throne, the count of every piece of its team, the leader included, is reset to 0 and paused,
/// starting again from 0 once it leaves (the user, 2027-01-02).
/// </summary>
public sealed record Defecting(int Turns);
