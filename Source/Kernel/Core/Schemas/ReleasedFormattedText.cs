// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.ProtectedValues;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Reads released identifiers, dates and times that an earlier version protected as quoted JSON text.
/// </summary>
internal static class ReleasedFormattedText
{
    const int MaxDepth = 8;
    static readonly string[] _formatsWithoutQuotes = ["guid", "uuid", "date-time", "date-time-offset", "date", "time"];

    /// <summary>
    /// Removes the JSON quotes from a released value whose format can never contain them.
    /// </summary>
    /// <param name="released">The released value.</param>
    /// <param name="schema">The schema of the protected value.</param>
    /// <returns>The plain text, or the same value when there is nothing to remove.</returns>
    /// <remarks>Free text is never changed, because its quotes can belong to the person's own value.</remarks>
    internal static JsonNode WithoutQuotes(JsonNode released, JsonSchema schema)
    {
        if (released is not JsonValue scalar || !scalar.TryGetValue<string>(out var text) ||
            text.Length < 2 || text[0] != '"' || text[^1] != '"' || !CanNotContainQuotes(schema, 0))
        {
            return released;
        }

        try
        {
            if (JsonNode.Parse(text) is not JsonValue parsed || !parsed.TryGetValue<string>(out var plain))
            {
                return released;
            }

            JsonNode restored = JsonValue.Create(plain);
            return AuthenticatedProtectedValue.HasKind(released) ? AuthenticatedProtectedValue.WithKind(restored) : restored;
        }
        catch (JsonException)
        {
            // The parser's message can contain the released value, so it is neither logged nor passed on.
            return released;
        }
    }

    static bool CanNotContainQuotes(JsonSchema schema, int depth)
    {
        if (depth > MaxDepth) return false;
        if (schema.Format is { } format) return IsFormatWithoutQuotes(format);
        if (schema.HasReference) return CanNotContainQuotes(schema.ActualTypeSchema, depth + 1);

        // A union only rules quotes out when every branch that can hold a value does.
        var branches = schema.AnyOf.Concat(schema.OneOf).Where(branch => !IsNull(branch)).ToArray();
        return branches.Length > 0
            ? Array.TrueForAll(branches, branch => CanNotContainQuotes(branch, depth + 1))
            : schema.AllOf.Any(part => CanNotContainQuotes(part, depth + 1));
    }

    static bool IsNull(JsonSchema branch) => (branch.HasReference ? branch.ActualTypeSchema : branch).Type == JsonObjectType.Null;

    static bool IsFormatWithoutQuotes(string format) =>
        _formatsWithoutQuotes.Contains(format.TrimEnd('?'), StringComparer.OrdinalIgnoreCase);
}
