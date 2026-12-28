// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Projections.for_CachingProjectionDefinitionsStorage.given;

/// <summary>
/// Represents the storage that the projection-definition caches of several silos share.
/// </summary>
public class SharedProjectionDefinitionsStorage : IProjectionDefinitionsStorage
{
    readonly ConcurrentDictionary<ProjectionId, ProjectionDefinition> _definitions = new();
    readonly ConcurrentDictionary<ProjectionId, string> _registrants = new();

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionDefinition>> GetAll() => Task.FromResult<IEnumerable<ProjectionDefinition>>(_definitions.Values.ToArray());

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionDefinition>> GetProducersFor(ReadModelIdentifier readModel, ProjectionId? namedProjection) =>
        Task.FromResult<IEnumerable<ProjectionDefinition>>(_definitions.Values.Where(definition =>
            definition.ReadModel == readModel || definition.Identifier == namedProjection).ToArray());

    /// <inheritdoc/>
    public Task<bool> Has(ProjectionId id) => Task.FromResult(_definitions.ContainsKey(id));

    /// <inheritdoc/>
    public Task<ProjectionDefinition> Get(ProjectionId id) => Task.FromResult(_definitions[id]);

    /// <inheritdoc/>
    public Task<ProjectionDefinition?> FindOrDefault(ProjectionId id) =>
        Task.FromResult(_definitions.TryGetValue(id, out var definition) ? definition : null);

    /// <inheritdoc/>
    public Task Delete(ProjectionId id)
    {
        _definitions.TryRemove(id, out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteWithRegistrant(ProjectionId id)
    {
        _registrants.TryRemove(id, out _);
        return Delete(id);
    }

    /// <inheritdoc/>
    public Task Save(ProjectionDefinition definition)
    {
        _definitions[definition.Identifier] = definition;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> TrySetVersion(ProjectionId id, string? expectedVersion, string? version)
    {
        while (_definitions.TryGetValue(id, out var definition))
        {
            if (definition.Version == version) return Task.FromResult(true);
            if (definition.Version != expectedVersion) return Task.FromResult(false);
            if (_definitions.TryUpdate(id, definition with { Version = version }, definition)) return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<ProjectionId, string>> GetRegistrants() =>
        Task.FromResult<IReadOnlyDictionary<ProjectionId, string>>(new Dictionary<ProjectionId, string>(_registrants));

    /// <inheritdoc/>
    public Task SetRegistrants(IReadOnlyDictionary<ProjectionId, string> registrants)
    {
        foreach (var (id, registrant) in registrants)
        {
            _registrants[id] = registrant;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task ClearRegistrants()
    {
        _registrants.Clear();
        return Task.CompletedTask;
    }
}
