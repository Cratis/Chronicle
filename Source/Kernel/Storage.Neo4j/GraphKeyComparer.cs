// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Compares keys the way Cypher does: an integral double equals the long of the same value, a date and time is its instant and
/// its offset, because the database keeps both, and a list is compared item by item. Values of different kinds are never equal.
/// </summary>
internal sealed class GraphKeyComparer : IEqualityComparer<object?>
{
    /// <summary>
    /// Gets the instance.
    /// </summary>
    public static readonly GraphKeyComparer Instance = new();

    /// <inheritdoc/>
    public new bool Equals(object? x, object? y) => (x, y) switch
    {
        (null, null) => true,
        (null, _) or (_, null) => false,
        (long a, long b) => a == b,
        (long a, double b) => IsIntegral(b) && (long)b == a,
        (double a, long b) => IsIntegral(a) && (long)a == b,
        (double a, double b) => a.Equals(b),
        (string a, string b) => string.Equals(a, b, StringComparison.Ordinal),
        (bool a, bool b) => a == b,
        (DateTimeOffset a, DateTimeOffset b) => a.UtcTicks == b.UtcTicks && a.Offset == b.Offset,
        (IList a, IList b) => ListsEqual(a, b),
        _ => false
    };

    /// <inheritdoc/>
    public int GetHashCode(object? obj) => obj switch
    {
        null => 0,
        long number => number.GetHashCode(),
        double number when IsIntegral(number) => ((long)number).GetHashCode(),
        double number => number.GetHashCode(),
        string text => StringComparer.Ordinal.GetHashCode(text),
        bool flag => flag.GetHashCode(),
        DateTimeOffset moment => HashCode.Combine(moment.UtcTicks, moment.Offset),
        IList list => ListHash(list),
        _ => obj.GetHashCode()
    };

    /// <summary>
    /// Gets whether a key holds a NaN, which the database never matches, not even with itself.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>True when the key, or an item of it, is NaN.</returns>
    public static bool HoldsNaN(object? key) => key switch
    {
        double number => double.IsNaN(number),
        float number => float.IsNaN(number),
        string => false,
        IEnumerable items => items.Cast<object?>().Any(HoldsNaN),
        _ => false
    };

    static bool IsIntegral(double value) => value >= -9.2233720368547758E18 && value < 9.2233720368547758E18 && Math.Floor(value) == value;

    static bool ListsEqual(IList a, IList b)
    {
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
        {
            if (!Instance.Equals(a[i], b[i])) return false;
        }

        return true;
    }

    static int ListHash(IList list)
    {
        var hash = default(HashCode);
        foreach (var item in list) hash.Add(Instance.GetHashCode(item));
        return hash.ToHashCode();
    }
}
