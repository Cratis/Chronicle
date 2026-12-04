// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Json;
using Cratis.Concepts;

namespace Cratis.Chronicle.Dynamic;

/// <summary>
/// Compares cross-type scalar keys without discarding information during conversion.
/// </summary>
internal static class ScalarKeyEquality
{
    /// <summary>
    /// Checks whether the underlying values match exactly or convert to each other without loss.
    /// </summary>
    /// <param name="left">The first scalar key, possibly wrapped in a concept.</param>
    /// <param name="right">The second scalar key, possibly wrapped in a concept.</param>
    /// <returns>Whether the two keys represent the same scalar value.</returns>
    internal static bool AreEquivalent(object left, object right)
    {
        var first = UnwrapKey(left);
        var second = UnwrapKey(right);
        if (first is null || second is null) return false;
        if (Equals(first, second)) return true;
        if (first is Guid firstGuid) return RepresentsGuid(second, firstGuid);
        if (second is Guid secondGuid) return RepresentsGuid(first, secondGuid);
        return RoundTrips(first, second);
    }

    static object? UnwrapKey(object key)
    {
        var value = key.IsConcept() ? key.GetConceptValue() : key;
        return value is JsonElement { ValueKind: JsonValueKind.String } text ? text.GetString() : value;
    }

    static bool RepresentsGuid(object value, Guid guid) => value is string text && Guid.TryParse(text, out var parsed) && guid == parsed;

    static bool RoundTrips(object first, object second)
    {
        try
        {
            return second.Equals(DecimalValues.ConvertTo(second.GetType(), first)) &&
                first.Equals(DecimalValues.ConvertTo(first.GetType(), second));
        }
        catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            return false;
        }
    }
}
