namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// The game a piece comes from: Western chess, Xiangqi, Janggi, Shogi, Makruk, Checkers or Tafl; or none of them, a
/// fairy piece (old, or made up). A bot may prefer the pieces of one. Othello's are the converting leaders: the
/// Evangelist (the user's word of 2026-11-20: an Othello player whose army is all Evangelists), and since edition 24
/// its kin, the Missionary, the Abbot, the Apostle and the Prophet.
/// </summary>
public enum Tradition
{
    Western,
    Xiangqi,
    Janggi,
    Shogi,
    Makruk,
    Fairy,
    Checkers,
    Tafl,
    Othello,
}
