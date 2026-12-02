namespace Net.NowhereAtAll.Zaturnava.Engine.Decisions;

/// <summary>
/// How strong a bot is built to be: for beginners, in between, or as strong as it can be made (the user's word of
/// 2026-12-02: a hard bot is hard because it was made so and every test bears it out, not because of how many bots
/// there are). Offered by it only where its ratings bear it out.
/// </summary>
public enum BotGrade
{
    Medium,
    Easy,
    Hard,
}
