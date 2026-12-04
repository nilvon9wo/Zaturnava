using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;

namespace Net.NowhereAtAll.Zaturnava.Application.Running;

/// <summary>
/// The dice every game is played with: each face drawn from the operating system's cryptographic random number
/// generator, which is fed by the machine's own entropy, draws every face as likely as every other, and cannot be
/// foreseen from the rolls before it (the user, 2026-12-04: "Is this really the 100% surest/safest way to implement
/// random dice which truly behave as randomly as properly manufactured dice I could roll on my table?"). Not
/// <see cref="RandomDice"/>, which a test seeds to roll alike every time.
/// </summary>
public sealed class SecureDice : IDiceRolling
{
    public ImmutableList<int> Roll([Required] DiceRequest request) =>
        [.. Enumerable.Range(0, request.Count).Select(_ => RandomNumberGenerator.GetInt32(1, request.Sides + 1))];
}
