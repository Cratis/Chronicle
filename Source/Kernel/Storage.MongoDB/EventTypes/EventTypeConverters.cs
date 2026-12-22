// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;

/// <summary>
/// Converter methods for working with <see cref="EventTypeSchema"/> converting to and from MongoDB representations.
/// </summary>
public static class EventTypeConverters
{
    /// <summary>
    /// Convert to a <see cref="EventType">MongoDB</see> representation.
    /// </summary>
    /// <param name="schema"><see cref="EventTypeSchema"/> to convert.</param>
    /// <returns>Converted <see cref="EventType"/>.</returns>
    public static EventType ToMongoDB(this EventTypeSchema schema)
    {
        return new EventType(
            schema.Type.Id,
            schema.Owner,
            schema.Source,
            schema.Type.Tombstone,
            new Dictionary<string, BsonDocument>
            {
                { schema.Type.Generation.ToString(), BsonDocument.Parse(schema.Schema.ToJson()) }
            },
            null,
            schema.Visibility,
            schema.Origin);
    }

    /// <summary>
    /// Convert a full <see cref="EventTypeDefinition"/> to a <see cref="EventType">MongoDB</see> representation.
    /// </summary>
    /// <param name="definition">The <see cref="EventTypeDefinition"/> to convert.</param>
    /// <param name="owner">The <see cref="EventTypeOwner"/>.</param>
    /// <param name="source">The <see cref="EventTypeSource"/>.</param>
    /// <param name="visibility">The <see cref="EventTypeVisibility"/>.</param>
    /// <param name="origin">The name of the event store the event type originates from when it is not the registering one, otherwise empty.</param>
    /// <returns>Converted <see cref="EventType"/>.</returns>
    public static EventType ToMongoDB(
        this EventTypeDefinition definition,
        EventTypeOwner owner = EventTypeOwner.Client,
        EventTypeSource source = EventTypeSource.Code,
        EventTypeVisibility visibility = EventTypeVisibility.Unspecified,
        string origin = "")
    {
        var schemas = definition.Generations.ToDictionary(
            g => g.Generation.ToString(),
            g => BsonDocument.Parse(g.Schema.ToJson()));

        var migrations = definition.Migrations.Select(m => new EventTypeMigration(
            m.FromGeneration,
            m.ToGeneration,
            BsonDocument.Parse(m.UpcastJmesPath?.ToJsonString() ?? "{}"),
            BsonDocument.Parse(m.DowncastJmesPath?.ToJsonString() ?? "{}"))).ToList();

        return new EventType(
            definition.Id,
            owner,
            source,
            definition.Tombstone,
            schemas,
            migrations,
            visibility,
            origin);
    }

    /// <summary>
    /// Convert to <see cref="EventTypeSchema"/> from <see cref="EventType"/>.
    /// </summary>
    /// <param name="schema"><see cref="EventType"/> to convert from.</param>
    /// <param name="generation">The exact <see cref="EventTypeGeneration"/> to use, or null for legacy lookup.</param>
    /// <returns>Converted <see cref="EventTypeSchema"/>.</returns>
    /// <exception cref="KeyNotFoundException">The specified generation is not stored.</exception>
    public static EventTypeSchema ToKernel(this EventType schema, EventTypeGeneration? generation = null)
    {
        var exact = generation is not null;
        generation ??= EventTypeGeneration.First;
        var generationKey = generation.ToString();
        var schemaBson = exact || schema.Schemas.ContainsKey(generationKey)
            ? schema.Schemas[generationKey]
            : schema.Schemas.First().Value;

        var result = JsonSchema.FromJson(schemaBson.ToSchemaJson());
        result.EnsureComplianceMetadata();

        return new EventTypeSchema(
            new Concepts.Events.EventType(
               schema.Id,
               generation,
               schema.Tombstone),
            schema.Owner,
            schema.Source,
            result,
            schema.Visibility,
            schema.Origin ?? string.Empty);
    }

    /// <summary>
    /// Convert to <see cref="EventTypeSchema"/> for the highest generation stored for an <see cref="EventType"/>.
    /// </summary>
    /// <param name="schema"><see cref="EventType"/> to convert from.</param>
    /// <returns>Converted <see cref="EventTypeSchema"/> carrying the latest generation.</returns>
    public static EventTypeSchema ToKernelForLatestGeneration(this EventType schema) =>
        schema.Schemas.Count == 0 ? schema.ToKernel() : schema.ToKernel(schema.GetLatestGeneration());

    /// <summary>
    /// Convert to one <see cref="EventTypeSchema"/> per generation stored for an <see cref="EventType"/>.
    /// </summary>
    /// <param name="schema"><see cref="EventType"/> to convert from.</param>
    /// <returns>Converted <see cref="EventTypeSchema">schemas</see>, one per generation.</returns>
    public static IEnumerable<EventTypeSchema> ToKernelForAllGenerations(this EventType schema) =>
        schema.Schemas.Keys.Select(_ => schema.ToKernel(new EventTypeGeneration(uint.Parse(_))));

    /// <summary>
    /// Get the highest <see cref="EventTypeGeneration"/> stored for an <see cref="EventType"/>.
    /// </summary>
    /// <param name="schema"><see cref="EventType"/> to get for.</param>
    /// <returns>The latest <see cref="EventTypeGeneration"/>, or the first generation if none are stored.</returns>
    public static EventTypeGeneration GetLatestGeneration(this EventType schema) =>
        schema.Schemas.Count == 0
            ? EventTypeGeneration.First
            : new EventTypeGeneration(schema.Schemas.Keys.Max(uint.Parse));

    /// <summary>
    /// Convert to <see cref="EventTypeDefinition"/> from <see cref="EventType"/>.
    /// </summary>
    /// <param name="eventType"><see cref="EventType"/> to convert from.</param>
    /// <returns>Converted <see cref="EventTypeDefinition"/>.</returns>
    public static EventTypeDefinition ToDefinition(this EventType eventType)
    {
        var generations = eventType.Schemas.Select(kvp =>
        {
            var generation = new EventTypeGeneration(uint.Parse(kvp.Key));
            var schema = JsonSchema.FromJson(kvp.Value.ToSchemaJson());
            schema.EnsureComplianceMetadata();
            return new EventTypeGenerationDefinition(generation, schema);
        }).ToList();

        var migrations = (eventType.Migrations ?? []).Select(m =>
        {
            var upcastJson = JsonNode.Parse(m.UpcastJmesPath.ToJson())?.AsObject() ?? new JsonObject();
            var downcastJson = JsonNode.Parse(m.DowncastJmesPath.ToJson())?.AsObject() ?? new JsonObject();
            return new EventTypeMigrationDefinition(m.FromGeneration, m.ToGeneration, [], upcastJson, downcastJson);
        }).ToList();

        return new EventTypeDefinition(
            eventType.Id,
            eventType.Owner,
            eventType.Tombstone,
            generations,
            migrations);
    }
}
