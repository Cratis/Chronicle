// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Reports and removes obsolete writer annotations without changing schema constraints or payload data.
/// </summary>
public static class JsonSchemaAnnotations
{
    /// <summary>
    /// The registration-only schema comment for properties a client deserializer needs to see in the payload.
    /// </summary>
    public const string JsonRequiredComment = "chronicle:json-required";

    /// <summary>
    /// Identifies a property whose requirement was relaxed by in-place evolution.
    /// </summary>
    internal const string AddedInPlace = "x-addedInPlace";

    static readonly string[] _cleanupKeywords = ["deprecated", "contentEncoding", "examples", "$comment"];

    /// <summary>
    /// Finds cleanup keywords at schema declarations, excluding property names and arbitrary data.
    /// </summary>
    /// <param name="schema">The schema root.</param>
    /// <returns>Keywords and their escaped schema paths.</returns>
    public static IReadOnlyList<(string Keyword, string Path)> FindAnnotationKeywords(JsonNode schema)
    {
        var keywords = DefaultOnlyPropertyRefinement.Pairs(schema, schema)
            .SelectMany(pair => _cleanupKeywords.Where(pair.Stored.ContainsKey).Select(keyword => (keyword, $"{pair.Path}/{keyword}")));
        return [.. keywords];
    }

    /// <summary>
    /// Creates a copy without cleanup annotations. Titles and descriptions are retained.
    /// </summary>
    /// <param name="schema">The schema root. It is not modified.</param>
    /// <returns>The normalized schema.</returns>
    public static JsonNode RemoveAnnotations(JsonNode schema)
    {
        var normalized = schema.DeepClone();
        RemoveKeywords(normalized, _cleanupKeywords);
        return normalized;
    }

    /// <summary>
    /// Ignores any caller-supplied in-place addition markers. Only the registrar can establish them.
    /// </summary>
    /// <param name="schema">The incoming schema.</param>
    public static void RemoveInPlaceAdditionMarkers(JsonSchema schema) => RemoveKeywords(schema.Node, [AddedInPlace]);

    /// <summary>
    /// Removes deserializer requirements after validation so they do not change the stored schema representation.
    /// </summary>
    /// <param name="schema">The validated incoming schema.</param>
    public static void RemoveJsonRequiredComments(JsonSchema schema) =>
        DefaultOnlyPropertyRefinement.Normalize(schema.Node, declaration =>
        {
            if (RequiresJsonPresence(declaration))
            {
                declaration.Remove("$comment");
            }
        });

    /// <summary>
    /// Checks whether the incoming declaration requires presence in JSON, even with a default value.
    /// </summary>
    /// <param name="declaration">The incoming property declaration.</param>
    /// <returns>Whether the client requires presence in the payload.</returns>
    internal static bool RequiresJsonPresence(JsonObject declaration) =>
        declaration["$comment"] is JsonValue comment && comment.TryGetValue<string>(out var value) && value == JsonRequiredComment;

    /// <summary>
    /// Removes the selected keywords using the shared schema-declaration walker.
    /// </summary>
    /// <param name="schema">The schema to modify.</param>
    /// <param name="keywords">The keywords to remove.</param>
    internal static void RemoveKeywords(JsonNode? schema, IEnumerable<string> keywords) =>
        DefaultOnlyPropertyRefinement.Normalize(schema, declaration =>
        {
            foreach (var keyword in keywords)
            {
                declaration.Remove(keyword);
            }
        });
}
