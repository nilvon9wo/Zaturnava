namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// How often a piece is dealt among its class's pieces, from <see cref="QuickArmy.TieredEdition"/> on (the user,
/// 2026-12-20): <see cref="Core"/> most, <see cref="Strong"/> and <see cref="Cheap"/> less but not rarely,
/// <see cref="Rare"/> and <see cref="Weak"/> seldom.
/// </summary>
public enum DealingTier
{
    /// <summary>Its class's mainstay (<see cref="QuickArmy.Core"/>).</summary>
    Core,

    /// <summary>Dearer and stronger than the core, far from the dearest (<see cref="QuickArmy.Strong"/>).</summary>
    Strong,

    /// <summary>Any other outlier, most of them cheaper than the core.</summary>
    Cheap,

    /// <summary>The dearest and most powerful of its class (<see cref="QuickArmy.Rare"/>).</summary>
    Rare,

    /// <summary>The cheapest and least of its class, dealt seldom (<see cref="QuickArmy.Weak"/>).</summary>
    Weak,
}
