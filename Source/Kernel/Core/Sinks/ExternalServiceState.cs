// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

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
        var firstKind = first.GetValueKind();
        var secondKind = second.GetValueKind();
        if (firstKind == JsonValueKind.Number && secondKind == JsonValueKind.Number)
        {
            if (decimal.TryParse(first.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) &&
                decimal.TryParse(second.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var b))
            {
                return a == b;
            }

            return Convert.ToDouble(first.ToJsonString(), CultureInfo.InvariantCulture) == Convert.ToDouble(second.ToJsonString(), CultureInfo.InvariantCulture);
        }

        if (firstKind == secondKind && firstKind is JsonValueKind.True or JsonValueKind.False) return true;
        if (firstKind == JsonValueKind.String && secondKind == JsonValueKind.String)
        {
            var left = first.GetValue<string>();
            var right = second.GetValue<string>();
            if (string.Equals(left, right, StringComparison.Ordinal)) return true;

            // The same moment written with another offset or precision is the same value.
            return DateTimeOffset.TryParse(left, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var leftMoment) &&
                DateTimeOffset.TryParse(right, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var rightMoment) &&
                leftMoment == rightMoment;
        }

        // The same value spelled as another kind, such as the number 1 and the text "1".
        return firstKind != secondKind && string.Equals(first.ToJsonString().Trim('"'), second.ToJsonString().Trim('"'), StringComparison.Ordinal);
    }
}
