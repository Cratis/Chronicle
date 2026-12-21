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

    static int? PruneAdditions(JsonObject stored, JsonObject incoming, bool allowDefault)
    {
        var additions = PruneProperties(stored, incoming, allowDefault);
        foreach (var keyword in _definitionKeywords)
        {
            if (incoming[keyword] is not JsonObject definitions)
            {
                continue;
            }

            var storedDefinitions = stored[keyword] as JsonObject;
            additions += PruneDefinitions(storedDefinitions, definitions, allowDefault);

            if (storedDefinitions is null && definitions.Count == 0)
            {
                incoming.Remove(keyword);
            }
        }

        return additions;
    }

    static int? PruneDefinitions(JsonObject? stored, JsonObject incoming, bool allowDefault)
    {
        int? additions = 0;
        foreach (var definition in incoming.ToArray())
        {
            if (stored?[definition.Key] is JsonObject existing && definition.Value is JsonObject candidate)
            {
                additions += PruneAdditions(existing, candidate, allowDefault);
            }
            else if (stored?.ContainsKey(definition.Key) != true)
            {
                incoming.Remove(definition.Key);
            }
        }

        return additions;
    }

    static int? PruneProperties(JsonObject stored, JsonObject incoming, bool allowDefault)
    {
        if (incoming["properties"] is not JsonObject properties)
        {
            return 0;
        }

        var storedProperties = stored["properties"] as JsonObject;
        int? additions = 0;
        foreach (var property in properties.ToArray())
        {
            additions += PruneProperty(storedProperties, incoming, property, allowDefault);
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

    static int? PruneProperty(JsonObject? stored, JsonObject incoming, KeyValuePair<string, JsonNode?> property, bool allowDefault)
    {
        if (stored?.ContainsKey(property.Key) == true)
        {
            if (stored[property.Key] is JsonObject existing && property.Value is JsonObject candidate)
            {
                return PruneAdditions(existing, candidate, allowDefault);
            }

            return 0;
        }

        if (IsRequired(incoming, property.Key) && !RemoveSafeRequiredAddition(incoming, property, allowDefault))
        {
            return null;
        }

        incoming["properties"]!.AsObject().Remove(property.Key);
        return 1;
    }

    static bool RemoveSafeRequiredAddition(JsonObject schema, KeyValuePair<string, JsonNode?> property, bool allowDefault)
    {
        if (!CanOmitRequiredProperty(property.Value, allowDefault))
        {
            return false;
        }

        var required = schema["required"]!.AsArray();
        required.Remove(required.First(_ => _?.GetValue<string>() == property.Key));
        return true;
    }

    static bool CanOmitRequiredProperty(JsonNode? property, bool allowDefault)
    {
        if (property is not JsonObject definition)
        {
            return false;
        }

        // Legacy stored-side defaults remain compatible with older registrations. New required,
        // non-nullable additions are unsafe: payload validation does not materialize defaults.
        if (allowDefault && definition.ContainsKey("default"))
        {
            return true;
        }

        // The same rule payload validation applies to a missing required property (JsonSchemaExtensions.IsNullable):
        // "null" in the type, or a trailing ? on the format for a formatted type that has nowhere else to declare it.
        return (definition["type"] is JsonArray types && ContainsName(types, "null"))
            || (definition["type"] is JsonValue type && type.TryGetValue<string>(out var single) && single == "null")
            || (definition["format"] is JsonValue format && format.TryGetValue<string>(out var value) && value.EndsWith('?'));
    }

    static bool IsRequired(JsonObject schema, string property) =>
        schema["required"] is JsonArray required && ContainsName(required, property);

    static bool ContainsName(JsonArray array, string name) => array.Any(_ => _?.GetValue<string>() == name);
}
