// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Compares schema evolution without changing the meaning of stored event generations.
/// </summary>
public static class JsonSchemaCompatibilityExtensions
{
    const string EnumerationKey = "enum";
    const string EnumerationNamesKey = "x-enumNames";
    const string FormatKey = "format";
    const string DetailsKey = "details";
    const string DialectKey = "$schema";
    const string RequiredKey = "required";
    static readonly string[] _protectionKeys = ["compliance", "security"];
    static readonly string[] _annotationKeywords = ["title", "description", "deprecated", "examples", "$comment", "contentEncoding", JsonSchemaAnnotations.AddedInPlace];

    /// <summary>
    /// The dialect markers the Cratis clients write. A client that writes none describes the same shape as either.
    /// </summary>
    static readonly string[] _clientDialects = ["http://json-schema.org/draft-07/schema#", "https://json-schema.org/draft/2020-12/schema"];

    /// <summary>
    /// Determines whether a generated schema still describes the stored data.
    /// </summary>
    /// <param name="stored">The stored schema.</param>
    /// <param name="generated">The incoming schema.</param>
    /// <returns>Whether the schemas are compatible.</returns>
    /// <remarks>
    /// Annotation-only keywords (title, description, deprecated, examples, $comment, contentEncoding), a root $schema marker the clients write when the other schema has none, the free-text details of protection metadata,
    /// nullable format markers, the order of required members, growing or renamed enumerations and default-only property refinements are tolerated.
    /// Annotations are ignored only at schema declarations, never in payload data or property names.
    /// Protection metadata may be added, but existing metadata may not be removed or changed.
    /// Other changes require a new generation. Default-only refinements work in both directions for rolling upgrades.
    /// </remarks>
    public static bool IsCompatibleWith(this JsonSchema stored, JsonSchema generated) => stored.DifferingKeywords(generated) is null;

    /// <summary>
    /// Finds the first difference a generated schema has that is not tolerated when compared with the stored one.
    /// </summary>
    /// <param name="stored">The stored schema.</param>
    /// <param name="generated">The incoming schema.</param>
    /// <returns>The JSON path and keyword of the first non-tolerated difference, or <see langword="null"/> when the schemas are compatible.</returns>
    /// <remarks>
    /// This is the one definition of what is tolerated; <see cref="IsCompatibleWith"/> is defined in terms of it,
    /// so a schema reported as compatible here is accepted by registration and the other way around.
    /// </remarks>
    public static SchemaDifference? DifferingKeywords(this JsonSchema stored, JsonSchema generated)
    {
        var storedNode = JsonNode.Parse(stored.ToJson());
        var generatedNode = JsonNode.Parse(stored.MorePrecise(generated).ToJson());
        StripNullableFormatMarkers(storedNode);
        StripNullableFormatMarkers(generatedNode);
        StripAnnotations(storedNode);
        StripAnnotations(generatedNode);
        StripUnmatchedClientDialect(storedNode, generatedNode);
        StripProtectionDetails(storedNode);
        StripProtectionDetails(generatedNode);
        SortRequiredMembers(storedNode);
        SortRequiredMembers(generatedNode);
        var tolerated = DefaultOnlyPropertyRefinement.EraseCompatibleDifferences(storedNode, generatedNode) &&
            TryEraseCompatibleEnumerations(storedNode, generatedNode);
        if (tolerated && JsonNode.DeepEquals(storedNode, generatedNode))
        {
            return null;
        }

        return storedNode is JsonObject previous && generatedNode is JsonObject incoming
            ? Locate(previous, incoming, "$")
            : new SchemaDifference("$", "schema");
    }

    /// <summary>
    /// Compares schemas without treating annotation-only keywords as a stored schema change.
    /// </summary>
    /// <param name="stored">The stored schema JSON.</param>
    /// <param name="incoming">The incoming schema JSON.</param>
    /// <returns>Whether the schemas differ only by annotations.</returns>
    /// <remarks>Ignores title, description, deprecated, examples, $comment and contentEncoding at schema declarations, and a root $schema marker the clients write when the other schema has none, never in payload data or property names. The order of required members is ignored as well.</remarks>
    public static bool EqualsIgnoringAnnotations(string stored, string incoming)
    {
        var storedNode = JsonNode.Parse(stored);
        var incomingNode = JsonNode.Parse(incoming);
        StripAnnotations(storedNode);
        StripAnnotations(incomingNode);
        StripUnmatchedClientDialect(storedNode, incomingNode);
        SortRequiredMembers(storedNode);
        SortRequiredMembers(incomingNode);
        return JsonNode.DeepEquals(storedNode, incomingNode);
    }

    /// <summary>
    /// Compares schemas without treating annotation-only keywords as a stored schema change.
    /// </summary>
    /// <param name="stored">The stored schema JSON.</param>
    /// <param name="incoming">The incoming schema JSON.</param>
    /// <returns>Whether the schemas differ only by annotations.</returns>
    [Obsolete("Use EqualsIgnoringAnnotations instead.")]
    public static bool EqualsIgnoringTitles(string stored, string incoming) => EqualsIgnoringAnnotations(stored, incoming);

    /// <summary>
    /// Retains typed defaulted properties and stored optionality for properties added in place.
    /// </summary>
    /// <param name="stored">The stored schema.</param>
    /// <param name="generated">The incoming schema.</param>
    /// <returns>The incoming schema with more precise stored properties retained.</returns>
    public static JsonSchema MorePrecise(this JsonSchema stored, JsonSchema generated)
    {
        var storedNode = JsonNode.Parse(stored.ToJson());
        var generatedNode = JsonNode.Parse(generated.ToJson())!.AsObject();
        DefaultOnlyPropertyRefinement.RetainPreciseProperties(storedNode, generatedNode);
        DefaultOnlyPropertyRefinement.RetainNullableMarkers(storedNode, generatedNode);
        SchemaEvolution.RetainInPlaceAdditions(storedNode, generatedNode);
        return new JsonSchema(generatedNode);
    }

    /// <summary>
    /// Retains stored properties, including their protection metadata, that a client submits as default-only.
    /// </summary>
    /// <param name="stored">The stored schema.</param>
    /// <param name="generated">The incoming schema.</param>
    /// <returns>The incoming schema with only its default-only properties refined.</returns>
    /// <remarks>
    /// Unlike <see cref="MorePrecise"/>, a removed nullable format marker is a change and is kept as submitted.
    /// Use this for schemas that may change without a new generation.
    /// </remarks>
    public static JsonSchema RetainingPreciseProperties(this JsonSchema stored, JsonSchema generated)
    {
        var generatedNode = JsonNode.Parse(generated.ToJson())!.AsObject();
        DefaultOnlyPropertyRefinement.RetainPreciseProperties(JsonNode.Parse(stored.ToJson()), generatedNode);
        return new JsonSchema(generatedNode);
    }

    /// <summary>
    /// Restores the complete declaration of default-only properties whose precise declaration carries protection metadata.
    /// </summary>
    /// <param name="legacy">The schema with default-only properties.</param>
    /// <param name="precise">The precise schema of the same type.</param>
    /// <returns>The legacy schema with its protected properties described precisely. Other properties keep the legacy shape.</returns>
    /// <remarks>
    /// The declaration is restored as a whole because the metadata can sit below the property, on the items of a collection for instance.
    /// </remarks>
    public static JsonSchema RestoringProtectedProperties(this JsonSchema legacy, JsonSchema precise)
    {
        var restored = JsonNode.Parse(legacy.ToJson())!.AsObject();
        DefaultOnlyPropertyRefinement.RestoreProtectedProperties(JsonNode.Parse(precise.ToJson()), restored);
        return new JsonSchema(restored);
    }

    /// <summary>
    /// Finds default-only properties whose precise declaration carries protection metadata.
    /// </summary>
    /// <param name="legacy">The schema with default-only properties.</param>
    /// <param name="precise">The precise schema of the same type.</param>
    /// <returns>The schema paths of the properties.</returns>
    public static IEnumerable<string> UnprotectedPropertyPaths(this JsonSchema legacy, JsonSchema precise) =>
        DefaultOnlyPropertyRefinement.UnprotectedProperties(JsonNode.Parse(precise.ToJson()), JsonNode.Parse(legacy.ToJson())).Select(pair => pair.Path);

    /// <summary>
    /// Checks whether existing protection metadata is retained in an incoming schema.
    /// </summary>
    /// <param name="stored">The stored schema.</param>
    /// <param name="generated">The incoming schema.</param>
    /// <returns>Whether no existing protection declaration was removed or changed.</returns>
    public static bool HasCompatibleProtectionMetadata(this JsonSchema stored, JsonSchema generated)
    {
        var storedNode = JsonNode.Parse(stored.ToJson());
        var generatedNode = JsonNode.Parse(stored.MorePrecise(generated).ToJson());
        StripProtectionDetails(storedNode);
        StripProtectionDetails(generatedNode);
        var incoming = DefaultOnlyPropertyRefinement.Pairs(storedNode, generatedNode).ToDictionary(pair => pair.Path, pair => pair.Generated);
        foreach (var (previous, _, _, path) in DefaultOnlyPropertyRefinement.Pairs(storedNode, storedNode))
        {
            // A disappeared declaration must not bypass the protection-removal check.
            var corresponding = incoming.GetValueOrDefault(path);
            if (!DefaultOnlyPropertyRefinement.MetadataOnlyAdded(previous["compliance"], corresponding?["compliance"]) ||
                !DefaultOnlyPropertyRefinement.MetadataOnlyAdded(previous["security"], corresponding?["security"]))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Finds schema paths that gained compliance or security metadata.
    /// </summary>
    /// <param name="stored">The stored schema.</param>
    /// <param name="generated">The incoming schema.</param>
    /// <returns>The paths with added protection metadata.</returns>
    public static IEnumerable<string> AddedProtectionMetadataPaths(this JsonSchema stored, JsonSchema generated) =>
        DefaultOnlyPropertyRefinement.AddedMetadataPaths(JsonNode.Parse(stored.ToJson()), JsonNode.Parse(generated.ToJson()));

    /// <summary>
    /// Determines whether a keyword is an annotation rather than a structural declaration.
    /// </summary>
    /// <param name="keyword">The schema keyword.</param>
    /// <returns>Whether the keyword is annotation-only.</returns>
    internal static bool IsAnnotationKeyword(string keyword) => _annotationKeywords.Contains(keyword);

    /// <summary>
    /// Strips annotation-only keywords from schema declarations, without visiting arbitrary default payloads or property maps.
    /// </summary>
    /// <param name="node">The schema node.</param>
    internal static void StripAnnotations(JsonNode? node) => JsonSchemaAnnotations.RemoveKeywords(node, _annotationKeywords);

    /// <summary>
    /// Strips the root dialect marker a client wrote when the schema it is compared with has no marker.
    /// </summary>
    /// <param name="stored">The root of the stored schema.</param>
    /// <param name="incoming">The root of the incoming schema.</param>
    /// <remarks>
    /// Two different markers are still compared, because dialects can give the same keyword a different meaning.
    /// So are markers of other dialects and markers below the root.
    /// </remarks>
    internal static void StripUnmatchedClientDialect(JsonNode? stored, JsonNode? incoming)
    {
        if (stored is not JsonObject storedRoot ||
            incoming is not JsonObject incomingRoot ||
            storedRoot.ContainsKey(DialectKey) == incomingRoot.ContainsKey(DialectKey))
        {
            return;
        }

        var marked = storedRoot.ContainsKey(DialectKey) ? storedRoot : incomingRoot;
        if (marked[DialectKey] is JsonValue marker &&
            marker.TryGetValue<string>(out var dialect) &&
            _clientDialects.Contains(dialect))
        {
            marked.Remove(DialectKey);
        }
    }

    /// <summary>
    /// Strips the free-text details from compliance and security metadata; the metadata type and scope remain.
    /// </summary>
    /// <param name="node">The schema node.</param>
    internal static void StripProtectionDetails(JsonNode? node) => DefaultOnlyPropertyRefinement.Normalize(node, schema =>
    {
        foreach (var key in _protectionKeys)
        {
            if (schema[key] is JsonArray entries)
            {
                entries.OfType<JsonObject>().ToList().ForEach(entry => entry.Remove(DetailsKey));
            }
        }
    });

    /// <summary>
    /// Strips nullable markers from format declarations.
    /// </summary>
    /// <param name="node">The schema node.</param>
    internal static void StripNullableFormatMarkers(JsonNode? node) => DefaultOnlyPropertyRefinement.Normalize(node, schema =>
    {
        if (schema[FormatKey] is JsonValue value && value.TryGetValue<string>(out var format) && format.EndsWith('?'))
        {
            var stripped = format[..^1];
            if (stripped.Length == 0)
            {
                // A bare marker on an unformatted type only declares nullability.
                schema.Remove(FormatKey);
            }
            else
            {
                schema[FormatKey] = stripped;
            }
        }
    });

    static SchemaDifference Locate(JsonObject stored, JsonObject generated, string path)
    {
        var key = stored.Select(_ => _.Key).Union(generated.Select(_ => _.Key))
            .FirstOrDefault(_ => !JsonNode.DeepEquals(stored[_], generated[_]));
        if (key is null)
        {
            return new(path, "schema");
        }

        return stored[key] is JsonObject previousChild && generated[key] is JsonObject incomingChild
            ? Locate(previousChild, incomingChild, $"{path}/{key.Replace("~", "~0").Replace("/", "~1")}")
            : new(path, key);
    }

    /// <summary>
    /// Sorts the required members. Their order has no meaning, so both sides are compared in the same order.
    /// </summary>
    /// <param name="node">The schema node.</param>
    static void SortRequiredMembers(JsonNode? node) => DefaultOnlyPropertyRefinement.Normalize(node, schema =>
    {
        if (schema[RequiredKey] is JsonArray { Count: > 1 } members)
        {
            schema[RequiredKey] = new JsonArray([.. members
                .OrderBy(JsonValues.Canonical, StringComparer.Ordinal)
                .Select(member => member?.DeepClone())]);
        }
    });

    static bool TryEraseCompatibleEnumerations(JsonNode? stored, JsonNode? generated)
    {
        foreach (var (previous, incoming, _, _) in DefaultOnlyPropertyRefinement.Pairs(stored, generated))
        {
            if (!previous.ContainsKey(EnumerationKey) && !incoming.ContainsKey(EnumerationKey))
            {
                continue;
            }
            if (previous[EnumerationKey] is not JsonArray storedMembers || incoming[EnumerationKey] is not JsonArray generatedMembers)
            {
                return false;
            }
            var declared = generatedMembers.Select(JsonValues.Canonical).ToHashSet(StringComparer.Ordinal);
            if (!storedMembers.Select(JsonValues.Canonical).All(declared.Contains))
            {
                return false;
            }
            previous.Remove(EnumerationKey);
            previous.Remove(EnumerationNamesKey);
            incoming.Remove(EnumerationKey);
            incoming.Remove(EnumerationNamesKey);
        }
        return true;
    }
}
