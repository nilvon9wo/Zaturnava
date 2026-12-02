using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Equality by what things hold, not by which instances they are: a game state reached twice, by different moves or
/// in different decisions, is the same state (records compare their collections only as references). Values of
/// simple types (numbers, text, enums, and structs such as ids) compare as they do themselves; dictionaries by their
/// keys, whatever their order, each key compared as it compares itself; sets whatever their order; other collections
/// in order; anything else by each of its public properties, so that no part of a state is ever left out, a part
/// added later included. Nothing a game state holds refers back to what holds it.
/// </summary>
internal sealed class Structural : IEqualityComparer<object?>
{
    public static readonly Structural Instance = new();

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Properties = new();

    public new bool Equals(object? x, object? y)
    {
        if (ReferenceEquals(x, y))
        {
            return true;
        }

        if (x is null || y is null || x.GetType() != y.GetType())
        {
            return false;
        }

        Type type = x.GetType();
        return x switch
        {
            _ when IsSimple(type) => x.Equals(y),
            IDictionary first => this.AreAlike(first, (IDictionary)y),
            IEnumerable first when IsSet(type) => this.AreAlikeSets(first, (IEnumerable)y),
            IEnumerable first => first.Cast<object?>().SequenceEqual(((IEnumerable)y).Cast<object?>(), this),
            _ => Array.TrueForAll(PropertiesOf(type), property =>
                this.Equals(property.GetValue(x), property.GetValue(y))
            ),
        };
    }

    public int GetHashCode(object? obj) =>
        obj switch
        {
            null => 0,
            _ when IsSimple(obj.GetType()) => obj.GetHashCode(),
            IDictionary dictionary => dictionary.Keys
                .Cast<object>()
                .Aggregate(0, (hash, key) => hash + HashCode.Combine(key, this.GetHashCode(dictionary[key]))),
            IEnumerable set when IsSet(obj.GetType()) =>
                set.Cast<object?>().Aggregate(0, (hash, item) => hash + this.GetHashCode(item)),
            IEnumerable sequence => sequence
                .Cast<object?>()
                .Aggregate(17, (hash, item) => HashCode.Combine(hash, this.GetHashCode(item))),
            _ => PropertiesOf(obj.GetType())
                .Aggregate(obj.GetType().GetHashCode(), (hash, property) =>
                    HashCode.Combine(hash, this.GetHashCode(property.GetValue(obj)))
                ),
        };

    private bool AreAlike(IDictionary first, IDictionary second) =>
        first.Count == second.Count
        && first.Keys.Cast<object>().All(key => second.Contains(key) && this.Equals(first[key], second[key]));

    private bool AreAlikeSets(IEnumerable first, IEnumerable second)
    {
        ImmutableList<object?> theirs = [.. second.Cast<object?>()];
        ImmutableList<object?> ours = [.. first.Cast<object?>()];
        return ours.Count == theirs.Count && ours.TrueForAll(item => theirs.Exists(other => this.Equals(item, other)));
    }

    private static bool IsSimple(Type type) => type.IsValueType || type == typeof(string);

    private static bool IsSet(Type type) =>
        Array.Exists(
            type.GetInterfaces(),
            face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(ISet<>)
        );

    private static PropertyInfo[] PropertiesOf(Type type) =>
        Properties.GetOrAdd(
            type,
            found => [.. found.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetIndexParameters().Length == 0)]
        );
}
