// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Classifies conservative, in-place additions without weakening generation validation.
/// </summary>
public static class SchemaEvolution
{
    static readonly string[] _definitionKeywords = ["$defs", "definitions"];

    /// <summary>
    /// Classifies an incoming schema against a stored generation, including referenced definitions.
    /// </summary>
    /// <param name="stored">The registered schema.</param>
    /// <param name="incoming">The incoming schema.</param>
    /// <returns>The relationship between the schemas.</returns>
    public static SchemaEvolutionKind Classify(JsonSchema stored, JsonSchema incoming)
    {
        if (JsonSchemaCompatibilityExtensions.EqualsIgnoringAnnotations(stored.ToJson(), incoming.ToJson()))
        {
            return SchemaEvolutionKind.Identical;
        }

        if (IsCompatible(stored, incoming))
        {
            return SchemaEvolutionKind.Tolerated;
        }

        if (IsPropertySetChange(stored, incoming, false))
        {
            return SchemaEvolutionKind.Additive;
        }

        return IsPropertySetChange(incoming, stored, true) ? SchemaEvolutionKind.Subset : SchemaEvolutionKind.Breaking;
    }

    /// <summary>
    /// Keeps properties added in place optional so existing payloads and older clients remain valid.
    /// </summary>
    /// <param name="stored">The existing generation.</param>
    /// <param name="replacement">The compatible replacement schema.</param>
    /// <returns>The replacement with its new properties marked and optional.</returns>
    public static JsonSchema KeepAdditionsOptional(JsonSchema stored, JsonSchema replacement)
    {
        var original = ToObject(stored);
        var candidate = ToObject(replacement);
        foreach (var (previous, incoming, _, _) in DefaultOnlyPropertyRefinement.Pairs(original, candidate))
        {
            if (incoming["properties"] is not JsonObject properties)
            {
                continue;
            }

            var oldProperties = previous["properties"] as JsonObject;
            foreach (var (name, property) in properties.Where(_ => oldProperties?.ContainsKey(_.Key) != true))
            {
                MarkAddition(property);
                RemoveRequiredProperty(previous, incoming, name);
            }
        }

        return new JsonSchema(candidate);
    }

    /// <summary>
    /// Carries forward the stored markers and keeps marked properties optional on re-registration.
    /// </summary>
    /// <param name="stored">The stored schema declarations.</param>
    /// <param name="generated">The incoming schema declarations to refine.</param>
    internal static void RetainInPlaceAdditions(JsonNode? stored, JsonNode? generated)
    {
        foreach (var (previous, incoming, _, _) in DefaultOnlyPropertyRefinement.Pairs(stored, generated))
        {
            if (previous["properties"] is not JsonObject oldProperties || incoming["properties"] is not JsonObject properties)
            {
                continue;
            }

            foreach (var (name, _) in oldProperties.Where(_ => IsMarkedAddition(_.Value)))
            {
                MarkAddition(properties[name]);
                RetainOptionality(previous, incoming, name);
            }
        }
    }

    static bool IsMarkedAddition(JsonNode? property) =>
        property is JsonObject declaration && declaration[JsonSchemaAnnotations.AddedInPlace] is JsonValue marker &&
        marker.TryGetValue<bool>(out var addedInPlace) && addedInPlace;

    static void MarkAddition(JsonNode? property)
    {
        if (property is JsonObject declaration)
        {
            declaration[JsonSchemaAnnotations.AddedInPlace] = true;
        }
    }

    static void RetainOptionality(JsonObject previous, JsonObject incoming, string name)
    {
        if (!IsRequired(previous, name) && IsRequired(incoming, name))
        {
            RemoveRequiredProperty(previous, incoming, name);
        }
    }

    static bool IsPropertySetChange(JsonSchema stored, JsonSchema incoming, bool subset)
    {
        // Payload validation looks properties up by name ignoring case, so a superset with two names that differ only
        // in case cannot validate any payload. Such a change is never an in-place addition.
        if (HasNamesDifferingOnlyInCase(incoming))
        {
            return false;
        }

        var original = ToObject(stored);
        var candidate = ToObject(incoming);
        var additions = PruneAdditions(original, candidate, subset);
        if (additions is null or <= 0)
        {
            return false;
        }

        var pruned = JsonSchema.FromJson(candidate.ToJsonString());

        // For a subset the candidate is the stored superset: compare shared definitions in
        // the stored-to-client direction too, so omitted protection metadata is not tolerated.
        var (baseline, proposed) = subset ? (pruned, stored) : (stored, pruned);
        return IsCompatible(baseline, proposed);
    }

    static bool HasNamesDifferingOnlyInCase(JsonSchema schema) => HasNamesDifferingOnlyInCase(schema, []);

    static bool HasNamesDifferingOnlyInCase(JsonSchema? schema, HashSet<(Uri Resource, JsonObject Root, string Origin)> walked)
    {
        // Walk schema declarations, not annotations. A $ref produces a clone, and identical declarations can resolve
        // references differently, so recognize visited declarations by their original location and resource scope.
        if (schema is null)
        {
            return false;
        }

        // Only a $ref is followed: ActualSchema would collapse an allOf to its base and lose the declaring schema's own properties.
        var actual = schema;
        for (var hops = 0; actual.HasReference && actual.Reference is { } target && hops < 32; hops++)
        {
            actual = target;
        }

        if (!walked.Add(actual.DeclarationIdentity))
        {
            return false;
        }

        var properties = actual.FlattenedProperties;
        return HasDuplicates(properties.Select(_ => _.Name))
            || properties.Any(_ => HasNamesDifferingOnlyInCase(_, walked))
            || HasNamesDifferingOnlyInCase(actual.Item, walked)
            || actual.AllOf.Any(_ => HasNamesDifferingOnlyInCase(_, walked))
            || actual.Definitions.Values.Any(_ => HasNamesDifferingOnlyInCase(_, walked));
    }

    static bool HasDuplicates(IEnumerable<string> names)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return names.Any(name => !seen.Add(name));
    }

    static JsonObject ToObject(JsonSchema schema) => JsonNode.Parse(schema.ToJson())!.AsObject();

    static bool IsCompatible(JsonSchema baseline, JsonSchema proposed) =>
        baseline.DifferingKeywords(baseline.MorePrecise(proposed)) is null;

    static int? PruneAdditions(JsonObject stored, JsonObject incoming, bool subset)
    {
        var additions = PruneProperties(stored, incoming, subset);
        if (stored["items"] is JsonObject storedItem && incoming["items"] is JsonObject incomingItem)
        {
            additions += PruneAdditions(storedItem, incomingItem, subset);
        }
        foreach (var keyword in _definitionKeywords)
        {
            if (incoming[keyword] is not JsonObject definitions)
            {
                continue;
            }

            var storedDefinitions = stored[keyword] as JsonObject;
            additions += PruneDefinitions(storedDefinitions, definitions, subset);

            if (storedDefinitions is null && definitions.Count == 0)
            {
                incoming.Remove(keyword);
            }
        }

        return additions;
    }

    static int? PruneDefinitions(JsonObject? stored, JsonObject incoming, bool subset)
    {
        int? additions = 0;
        foreach (var definition in incoming.ToArray())
        {
            if (stored?[definition.Key] is JsonObject existing && definition.Value is JsonObject candidate)
            {
                additions += PruneAdditions(existing, candidate, subset);
            }
            else if (stored?.ContainsKey(definition.Key) != true)
            {
                incoming.Remove(definition.Key);
            }
        }

        return additions;
    }

    static int? PruneProperties(JsonObject stored, JsonObject incoming, bool subset)
    {
        if (incoming["properties"] is not JsonObject properties)
        {
            return 0;
        }

        var storedProperties = stored["properties"] as JsonObject;
        int? additions = 0;
        foreach (var property in properties.ToArray())
        {
            additions += PruneProperty(storedProperties, incoming, property, subset);
        }

        if (storedProperties is null && properties.Count == 0)
        {
            incoming.Remove("properties");
        }

        RemoveEmptyRequired(stored, incoming);
        return additions;
    }

    static void RemoveEmptyRequired(JsonObject stored, JsonObject incoming)
    {
        if (stored["required"] is null && incoming["required"] is JsonArray { Count: 0 })
        {
            incoming.Remove("required");
        }
    }

    static int? PruneProperty(JsonObject? stored, JsonObject incoming, KeyValuePair<string, JsonNode?> property, bool subset)
    {
        if (stored?.ContainsKey(property.Key) == true)
        {
            if (stored[property.Key] is JsonObject existing && property.Value is JsonObject candidate)
            {
                return PruneAdditions(existing, candidate, subset);
            }

            return 0;
        }

        var required = IsRequired(incoming, property.Key);
        if (!CanPruneAddition(property.Value, required, subset))
        {
            return null;
        }

        if (required)
        {
            RemoveRequiredPropertyEntry(incoming, property.Key);
        }

        incoming["properties"]!.AsObject().Remove(property.Key);
        return 1;
    }

    static bool CanPruneAddition(JsonNode? property, bool required, bool subset)
    {
        if (subset)
        {
            return !required || CanOmitLegacyRequiredProperty(property);
        }

        // Registration checks whether an addition needs a default. A boolean schema cannot carry the marker
        // needed for idempotent re-registration.
        return property is JsonObject declaration ? !JsonSchemaAnnotations.RequiresJsonPresence(declaration) : !required;
    }

    static void RemoveRequiredProperty(JsonObject stored, JsonObject incoming, string name)
    {
        RemoveRequiredPropertyEntry(incoming, name);
        RemoveEmptyRequired(stored, incoming);
    }

    static void RemoveRequiredPropertyEntry(JsonObject schema, string name)
    {
        if (schema["required"] is JsonArray required)
        {
            for (var index = required.Count - 1; index >= 0; index--)
            {
                if (required[index]?.GetValue<string>() == name)
                {
                    required.RemoveAt(index);
                }
            }
        }
    }

    /// <summary>
    /// Preserves omission compatibility for historically required nullable or defaulted additions.
    /// </summary>
    /// <param name="property">The property omitted by the older client.</param>
    /// <returns>Whether the legacy required property was treated as omittable.</returns>
    static bool CanOmitLegacyRequiredProperty(JsonNode? property) =>
        property is JsonObject definition && (definition.ContainsKey("default")
            || (definition["type"] is JsonArray types && ContainsName(types, "null"))
            || (definition["type"] is JsonValue type && type.TryGetValue<string>(out var single) && single == "null")
            || (definition["format"] is JsonValue format && format.TryGetValue<string>(out var value) && value.EndsWith('?')));

    static bool IsRequired(JsonObject schema, string property) =>
        schema["required"] is JsonArray required && ContainsName(required, property);

    static bool ContainsName(JsonArray array, string name) => array.Any(_ => _?.GetValue<string>() == name);
}
