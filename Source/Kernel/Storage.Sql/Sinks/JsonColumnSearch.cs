// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Searches the loosely typed documents held in the JSON columns of a SQL read model table, comparing values as loosely as the stored form requires.
/// </summary>
internal static class JsonColumnSearch
{
    static readonly DateTime _postgreSqlEpoch = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Find a value at a path in a deserialized document, looking through every element of a list met on the way.
    /// </summary>
    /// <param name="node">The document node to search.</param>
    /// <param name="segments">The segments of the path to the value.</param>
    /// <param name="index">The index of the segment to continue from.</param>
    /// <param name="target">The value to find.</param>
    /// <returns>True if the value is found, false if not.</returns>
    internal static bool TryFindValueInDeserialized(object? node, IPropertyPathSegment[] segments, int index, object target)
    {
        if (node is null || index >= segments.Length)
        {
            return false;
        }

        return node switch
        {
            IList<object?> list => list.Any(item => TryFindValueInDeserialized(item, segments, index, target)),
            IDictionary<string, object?> dict => TryFindValueInDictionary(dict, segments, index, target),
            _ => index == segments.Length - 1 && CompareLoose(node, target)
        };
    }

    /// <summary>
    /// Compare two values as equal when they are equal, equal as concepts, or equal as text.
    /// Times match to the microsecond, the coarsest precision among the supported databases, which is that of PostgreSQL.
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <param name="target">The value to compare with.</param>
    /// <returns>True if they match, false if not.</returns>
    internal static bool CompareLoose(object? value, object? target)
    {
        if (ChildKeyComparison.RequiresStructuralComparison(value, target))
        {
            return ChildKeyComparison.AreEqual(value, target);
        }

        if (value is null || target is null)
        {
            return value is null && target is null;
        }

        if (value.Equals(target) || MatchesConceptValue(value, target))
        {
            return true;
        }

        return string.Equals(value.ToString(), target.ToString(), StringComparison.Ordinal) &&
            !TimeValues.Differ(value, target, KeptMicroseconds);
    }

    /// <summary>
    /// Gets the microseconds a PostgreSQL column keeps for a time. Dates are counted from the year 2000 and cut towards it, as Npgsql writes them.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <returns>The number of microseconds.</returns>
    internal static long KeptMicroseconds(object time) =>
        (TimeValues.Ticks(time) - (time is TimeOnly ? 0 : _postgreSqlEpoch.Ticks)) / TimeSpan.TicksPerMicrosecond;

    static bool TryFindValueInDictionary(IDictionary<string, object?> dict, IPropertyPathSegment[] segments, int index, object target)
    {
        if (!dict.TryGetValue(segments[index].Value, out var value))
        {
            return false;
        }

        return index == segments.Length - 1
            ? CompareLoose(value, target)
            : TryFindValueInDeserialized(value, segments, index + 1, target);
    }

    static bool MatchesConceptValue(object value, object target) =>
        (target.IsConcept() && value.Equals(target.GetConceptValue())) ||
        (value.IsConcept() && (value.GetConceptValue()?.Equals(target) ?? false));
}
