// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Read-only access to the parsed schemas in a synthetic catalog.</summary>
/// <param name="catalog">The shared shape catalog.</param>
internal sealed class ShapeEventTypes(ShapeCatalog catalog) : IEventTypesStorage
{
    readonly Dictionary<EventTypeId, Task<EventTypeSchema>> _schemas = catalog.EventTypes.ToDictionary(type => new EventTypeId(type.Id), ParseSchema);

    /// <inheritdoc/>
    public async Task<bool> HasFor(EventTypeId type, EventTypeGeneration? generation = default) =>
        _schemas.TryGetValue(type, out var schema) && (generation is null || (await schema).Type.Generation == generation);

    /// <inheritdoc/>
    public async Task<EventTypeSchema> GetFor(EventTypeId type, EventTypeGeneration? generation = default)
    {
        if (_schemas.TryGetValue(type, out var pending))
        {
            var schema = await pending;
            if (generation is null || schema.Type.Generation == generation) return schema;
        }

        throw new NotSupportedException($"Shape schema not found for {type} generation {generation}.");
    }

    /// <inheritdoc/>
    public void Invalidate(EventTypeId eventTypeId)
    {
    }

    /// <inheritdoc/>
    public Task<EventTypeRegistrationResult> RegisterIfAbsent(EventTypeToRegister eventType) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<bool> ReplaceSchema(EventTypeId eventTypeId, EventTypeGeneration generation, JsonSchema schema) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<bool> TryReplaceSchema(EventTypeId eventTypeId, EventTypeGeneration generation, JsonSchema expected, JsonSchema schema) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<bool> Register(EventType type, JsonSchema schema, EventTypeOwner owner = EventTypeOwner.Client, EventTypeSource source = EventTypeSource.Code, EventTypeVisibility visibility = EventTypeVisibility.Unspecified, string origin = "") => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<bool> Register(EventTypeDefinition definition) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<IEnumerable<EventTypeSchema>> GetLatestForAllEventTypes() => throw new NotSupportedException();

    /// <inheritdoc/>
    public ISubject<IEnumerable<EventTypeSchema>> ObserveLatestForAllEventTypes() => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<IEnumerable<EventTypeDefinition>> GetAllDefinitions() => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<EventTypeDefinition> GetDefinition(EventTypeId eventTypeId) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task RecordMigrationsVersion(EventTypeId eventTypeId, EventTypeMigrationsVersion version, IEnumerable<EventTypeMigrationDefinition> migrations) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<IEnumerable<EventTypeSchema>> GetAllGenerationsForEventType(EventType eventType) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<IEnumerable<EventTypeSchema>> GetFor(IEnumerable<EventTypeId> eventTypeIds) => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<IEnumerable<EventTypeSchema>> GetFor(IEnumerable<EventType> eventTypes) => throw new NotSupportedException();

    static async Task<EventTypeSchema> ParseSchema(ShapeEventType type) => new(
        new EventType(type.Id, type.Generation), EventTypeOwner.None, EventTypeSource.Unknown, await JsonSchema.FromJsonAsync(type.Schema));
}
