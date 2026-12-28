// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Projections.Definitions;
using Cratis.Chronicle.Storage.Projections;
using MongoDB.Driver;
using ProjectionDefinition = Cratis.Chronicle.Concepts.Projections.Definitions.ProjectionDefinition;

namespace Cratis.Chronicle.Storage.MongoDB.Projections;

/// <summary>
/// Represents a <see cref="IProjectionDefinitionsStorage"/> for projection definitions in MongoDB.
/// </summary>
/// <param name="eventStoreDatabase">The <see cref="IEventStoreDatabase"/>.</param>
public class ProjectionDefinitionsStorage(
    IEventStoreDatabase eventStoreDatabase) : IProjectionDefinitionsStorage
{
    static readonly TimeSpan _lookupBudget = TimeSpan.FromSeconds(2);
    readonly ConcurrentDictionary<string, byte> _ensuredIndexes = new();

    /// <summary>Gets the indexes for finding producers by read model identifier.</summary>
    internal static IReadOnlyList<CreateIndexModel<Projection>> Indexes { get; } =
    [
        new(
            Builders<Projection>.IndexKeys.Ascending(projection => projection.ReadModel.Identifier),
            new CreateIndexOptions { Name = "readModelIdentifier" })
    ];

    IMongoCollection<Projection> Collection => eventStoreDatabase.GetCollection<Projection>(WellKnownCollectionNames.ProjectionDefinitions);

    IMongoCollection<ProjectionRegistrant> Registrants => eventStoreDatabase.GetCollection<ProjectionRegistrant>(WellKnownCollectionNames.ProjectionRegistrants);

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionDefinition>> GetAll()
    {
        using var result = await Collection.FindAsync(FilterDefinition<Projection>.Empty);
        var projections = await result.ToListAsync();
        return projections.Select(projection => projection.Definitions.Last().Value.ToKernel()).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionDefinition>> GetProducersFor(ReadModelIdentifier readModel, ProjectionId? namedProjection)
    {
        var collection = Collection;
        await collection.EnsureIndexesOnceAsync(_ensuredIndexes, Indexes.ToArray());
        var filter = Builders<Projection>.Filter.Eq(projection => projection.ReadModel.Identifier, readModel);
        if (namedProjection is not null)
        {
            filter |= Builders<Projection>.Filter.Eq(projection => projection.Id, namedProjection);
        }
        using var result = await collection.FindAsync(filter);
        var projections = await result.ToListAsync();
        return projections.Select(projection => projection.Definitions.Last().Value.ToKernel()).ToArray();
    }

    /// <inheritdoc/>
    public Task<bool> Has(ProjectionId id) => Collection.Find(_ => _.Id == id).AnyAsync();

    /// <inheritdoc/>
    public async Task<ProjectionDefinition> Get(ProjectionId id)
    {
        using var result = await Collection.FindAsync(_ => _.Id == id);
        var projection = await result.SingleAsync();
        return projection.Definitions.Last().Value.ToKernel();
    }

    /// <inheritdoc/>
    public async Task<ProjectionDefinition?> FindOrDefault(ProjectionId id)
    {
        // A skip decision must never rest on a lagging secondary or an uncommitted view: read the primary linearizably.
        // The whole lookup, server selection and network included, has a short budget; running out throws so the caller writes.
        using var budget = new CancellationTokenSource(_lookupBudget);
        var linearizable = Collection
            .WithReadPreference(ReadPreference.Primary)
            .WithReadConcern(ReadConcern.Linearizable);
        using var result = await linearizable.FindAsync(_ => _.Id == id, new FindOptions<Projection> { MaxTime = _lookupBudget }, budget.Token);
        var projection = await result.SingleOrDefaultAsync(budget.Token);
        return projection?.Definitions.Last().Value.ToKernel();
    }

    /// <inheritdoc/>
    public Task Delete(ProjectionId id) =>
        Collection.DeleteOneAsync(_ => _.Id == id);

    /// <inheritdoc/>
    public async Task DeleteWithRegistrant(ProjectionId id)
    {
        // Removing the registrant first means an interrupted delete leaves the projection without a registrant, never with a stale one.
        await Registrants.DeleteOneAsync(_ => _.Id == id);
        await Delete(id);
    }

    /// <inheritdoc/>
    public async Task Save(ProjectionDefinition definition)
    {
        var projection = new Projection(
            definition.Identifier,
            definition.Owner,
            new(definition.ReadModel, ReadModelGeneration.First),
            new Dictionary<string, Definitions.ProjectionDefinition>
            {
                { ProjectionGeneration.First.ToString(), definition.ToMongoDB() }
            });
        await Collection.ReplaceOneAsync(
            filter: _ => _.Id == definition.Identifier,
            replacement: projection,
            options: new ReplaceOptions { IsUpsert = true });
    }

    /// <inheritdoc/>
    public async Task<bool> TrySetVersion(ProjectionId id, string? expectedVersion, string? version)
    {
        var generationPath = $"definitions.{ProjectionGeneration.First}";
        var versionPath = $"{generationPath}.version";
        var filter = Builders<Projection>.Filter;
        var result = await Collection.UpdateOneAsync(
            filter.Eq(projection => projection.Id, id) &
            filter.Exists(generationPath) &
            (filter.Eq(versionPath, expectedVersion) | filter.Eq(versionPath, version)),
            Builders<Projection>.Update.Set(versionPath, version),
            new UpdateOptions { Collation = Collation.Simple });
        return result.MatchedCount == 1;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ProjectionId, string>> GetRegistrants()
    {
        using var result = await Registrants.FindAsync(FilterDefinition<ProjectionRegistrant>.Empty);
        var registrants = await result.ToListAsync();
        return registrants.ToDictionary(registrant => registrant.Id, registrant => registrant.Registrant);
    }

    /// <inheritdoc/>
    public async Task SetRegistrants(IReadOnlyDictionary<ProjectionId, string> registrants)
    {
        if (registrants.Count == 0) return;

        var writes = registrants.Select(registrant => new ReplaceOneModel<ProjectionRegistrant>(
            Builders<ProjectionRegistrant>.Filter.Eq(_ => _.Id, registrant.Key),
            new ProjectionRegistrant(registrant.Key, registrant.Value))
        {
            IsUpsert = true
        });
        await Registrants.BulkWriteAsync(writes);
    }

    /// <inheritdoc/>
    public Task ClearRegistrants() => Registrants.DeleteManyAsync(FilterDefinition<ProjectionRegistrant>.Empty);
}
