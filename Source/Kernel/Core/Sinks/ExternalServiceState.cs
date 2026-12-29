// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Compares the state a sink computed with the state an external service holds, so a write is only made when they differ.
/// </summary>
/// <remarks>
/// Only the properties of the computed state take part: an external service may keep more than the read model has, such as its own
/// timestamps or entity tags, and that must not look like a difference. Property names are compared without regard to case, numbers by
/// value, and a missing property equals a null one.
/// </remarks>
public static class ExternalServiceState
{
    static readonly string[] _clockFormats = ["HH:mm:ss", "HH:mm:ss.FFFFFFF"];

    /// <summary>
    /// Check whether the state an external service holds is the computed state.
    /// </summary>
    /// <param name="computed">The state the sink computed.</param>
    /// <param name="readBack">The state read back from the external service.</param>
    /// <returns>True when every property of the computed state has the same, normalized, value in the read back state.</returns>
    public static bool AreEquivalent(JsonObject computed, JsonObject readBack) => ObjectsMatch(computed, readBack);

    static bool ObjectsMatch(JsonObject computed, JsonObject readBack)
    {
        foreach (var (name, value) in computed)
        {
            var other = Find(readBack, name);
            if (!NodesMatch(value, other)) return false;
        }

        return true;
    }

    static JsonNode? Find(JsonObject source, string name)
    {
        foreach (var (candidate, value) in source)
        {
            if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)) return value;
        }

        return null;
    }

    static bool NodesMatch(JsonNode? computed, JsonNode? readBack)
    {
        if (IsEmpty(computed) && IsEmpty(readBack)) return true;
        if (computed is null || readBack is null) return false;

        return (computed, readBack) switch
        {
            (JsonObject first, JsonObject second) => ObjectsMatch(first, second),
            (JsonArray first, JsonArray second) => first.Count == second.Count && first.Zip(second).All(_ => NodesMatch(_.First, _.Second)),
            (JsonValue first, JsonValue second) => ValuesMatch(first, second),
            _ => false
        };
    }

    static bool IsEmpty(JsonNode? node) => node is null || (node is JsonValue value && value.GetValueKind() == JsonValueKind.Null);

    static bool ValuesMatch(JsonValue first, JsonValue second)
    {
        var kind = first.GetValueKind();
        var otherKind = second.GetValueKind();
        if (kind != otherKind)
        {
            // The same value spelled as another kind, such as the number 1 and the text "1".
            return string.Equals(first.ToJsonString().Trim('"'), second.ToJsonString().Trim('"'), StringComparison.Ordinal);
        }

        return kind switch
        {
            JsonValueKind.Number => NumbersMatch(first.ToJsonString(), second.ToJsonString()),
            JsonValueKind.String => TextsMatch(JsonValues.GetString(first), JsonValues.GetString(second)),
            JsonValueKind.True or JsonValueKind.False => true,
            _ => false
        };
    }

    static bool NumbersMatch(string left, string right) =>
        decimal.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) &&
        decimal.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out var b)
            ? a == b
            : Convert.ToDouble(left, CultureInfo.InvariantCulture) == Convert.ToDouble(right, CultureInfo.InvariantCulture);

    static bool TextsMatch(string left, string right)
    {
        if (string.Equals(left, right, StringComparison.Ordinal)) return true;

        // A time without a date can vary in fractional precision, but must not match a timestamp.
        var leftTime = ParseClock(left);
        var rightTime = ParseClock(right);
        if (leftTime.HasValue || rightTime.HasValue) return leftTime == rightTime;

        // A date without a time must also stay distinct from a timestamp.
        if (IsDate(left) || IsDate(right)) return false;

        // The same moment written with another offset or precision is the same value.
        return ParseMoment(left) is { } leftMoment && leftMoment == ParseMoment(right);
    }

    static TimeOnly? ParseClock(string value) =>
        TimeOnly.TryParseExact(value, _clockFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock) ? clock : null;

    static bool IsDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    static DateTimeOffset? ParseMoment(string value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var moment) ? moment : null;
}
