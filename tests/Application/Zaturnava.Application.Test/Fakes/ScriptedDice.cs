using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;

/// <summary>Dice that roll <paramref name="values"/> in turn, die by die, and then 1s.</summary>
internal sealed class ScriptedDice(params int[] values) : IDiceRolling
{
    private readonly Queue<int> _values = new(values);

    public ImmutableList<int> Roll([Required] DiceRequest request) =>
        [.. Enumerable.Range(0, request.Count).Select(_ => this._values.TryDequeue(out int value) ? value : 1)];
}
