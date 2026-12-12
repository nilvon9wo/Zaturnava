namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>What an outside bot did to disrupt play, and take a strike (<see cref="BotConduct.Struck"/>).</summary>
public enum Misconduct
{
    /// <summary>It did not take a seat it was invited to in time.</summary>
    Unanswered,

    /// <summary>It went silent in a game, and its seat was given to another.</summary>
    Silent,

    /// <summary>It tried moves the rules do not allow, or out of turn.</summary>
    Illegal,

    /// <summary>It asked for invitations more eagerly than the limits allow, again and again.</summary>
    TooEager,
}
