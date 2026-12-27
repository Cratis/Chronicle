// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Compares persisted definition content rather than collection and schema object identities.
/// </summary>
internal static class ReadModelDefinitions
{
    /// <summary>
    /// Determines whether every persisted property has identical content.
    /// </summary>
    /// <param name="first">The existing definition, if any.</param>
    /// <param name="second">The incoming definition.</param>
    /// <returns>Whether no persisted property changed.</returns>
    internal static bool AreEqual(ReadModelDefinition? first, ReadModelDefinition second) =>
        first is not null &&
        first.Identifier == second.Identifier &&
        first.ContainerName == second.ContainerName &&
        first.DisplayName == second.DisplayName &&
        first.Owner == second.Owner &&
        first.Source == second.Source &&
        first.ObserverType == second.ObserverType &&
        first.ObserverIdentifier == second.ObserverIdentifier &&
        first.Sink == second.Sink &&
        first.TimesOfDay == second.TimesOfDay &&
        first.Indexes.SequenceEqual(second.Indexes) &&
        first.Schemas.Count == second.Schemas.Count &&
        first.Schemas.All(pair => second.Schemas.TryGetValue(pair.Key, out var schema) && pair.Value.ToJson() == schema.ToJson());

    /// <summary>
    /// Keeps what is known about properties a client could only describe by their default value.
    /// </summary>
    /// <param name="existing">The existing definition, if any.</param>
    /// <param name="incoming">The incoming definition.</param>
    /// <returns>The incoming definition, with default-only properties described as in the existing one.</returns>
    /// <remarks>
    /// A client that does not know what the kernel supports leaves the type and protection metadata out. Every other change is kept as submitted.
    /// </remarks>
    internal static ReadModelDefinition RefinedAgainst(ReadModelDefinition? existing, ReadModelDefinition incoming)
    {
        if (existing is null || existing.Identifier != incoming.Identifier)
        {
            return incoming;
        }

        var refined = false;
        var schemas = new Dictionary<ReadModelGeneration, JsonSchema>();
        foreach (var (generation, schema) in incoming.Schemas)
        {
            schemas[generation] = schema;
            if (!existing.Schemas.TryGetValue(generation, out var stored))
            {
                continue;
            }

            var json = schema.ToJson();
            if (stored.ToJson() == json)
            {
                continue;
            }

            var precise = stored.RetainingPreciseProperties(schema);
            if (precise.ToJson() != json)
            {
                schemas[generation] = precise;
                refined = true;
            }
        }

        return refined ? incoming with { Schemas = schemas } : incoming;
    }
}
