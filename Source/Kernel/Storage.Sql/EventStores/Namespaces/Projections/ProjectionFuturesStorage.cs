// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Projections;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections;

/// <summary>
/// Represents a SQL implementation of <see cref="IProjectionFuturesStorage"/>.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="namespace">The name of the namespace.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
/// <param name="jsonSerializerOptions">The JSON serializer options.</param>
public class ProjectionFuturesStorage(EventStoreName eventStore, EventStoreNamespaceName @namespace, IDatabase database, JsonSerializerOptions jsonSerializerOptions) : IProjectionFuturesStorage
{
    /// <inheritdoc/>
    public async Task Save(ProjectionId projectionId, ProjectionFuture future)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entity = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .FirstOrDefaultAsync(f => f.Id == future.Id.Value.ToString());

        if (entity is null)
        {
            entity = ProjectionFuturesConverters.ToEntity(projectionId, future, jsonSerializerOptions);
            await scope.DbContext.ProjectionFutures.Upsert(entity);
        }
        else
        {
            var updated = ProjectionFuturesConverters.ToEntity(projectionId, future, jsonSerializerOptions);
            entity.EventSequenceId = updated.EventSequenceId;
            entity.EventSequenceNumber = updated.EventSequenceNumber;
            entity.EventTypeId = updated.EventTypeId;
            entity.EventTypeGeneration = updated.EventTypeGeneration;
            entity.EventSourceId = updated.EventSourceId;
            entity.EventContentJson = updated.EventContentJson;
            entity.EventContextJson = updated.EventContextJson;
            entity.ParentPath = updated.ParentPath;
            entity.ChildPath = updated.ChildPath;
            entity.IdentifiedByProperty = updated.IdentifiedByProperty;
            entity.ParentIdentifiedByProperty = updated.ParentIdentifiedByProperty;
            entity.ParentKeyJson = updated.ParentKeyJson;
            entity.CanonicalParentKey = updated.CanonicalParentKey;
            entity.ParentKeyHash = updated.ParentKeyHash;
            entity.Created = updated.Created;
            if (future.IsReference)
            {
                entity.State = entity.State is ProjectionFutureEntity.ParkedState or ProjectionFutureEntity.ParkedReferenceState
                    ? ProjectionFutureEntity.ParkedReferenceState
                    : ProjectionFutureEntity.PendingReferenceState;
            }
            await scope.DbContext.SaveChangesAsync();
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionFuture>> GetForProjection(ProjectionId projectionId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => f.State == null || f.State == 0 || f.State == ProjectionFutureEntity.PendingReferenceState)
            .ToListAsync();

        return entities.Select(entity => ProjectionFuturesConverters.ToProjectionFuture(entity, jsonSerializerOptions)).ToArray();
    }

    /// <inheritdoc/>
    public async Task Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        // Update only, in one statement: a future that is gone (or removed concurrently) matches no row and stays gone.
        var id = futureId.Value.ToString();
        await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => f.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(f => f.State, f => f.State == ProjectionFutureEntity.PendingReferenceState || f.State == ProjectionFutureEntity.ParkedReferenceState
                    ? ProjectionFutureEntity.ParkedReferenceState : ProjectionFutureEntity.ParkedState)
                .SetProperty(f => f.ParkedAt, at)
                .SetProperty(f => f.ParkReason, reason.Value));
    }

    /// <inheritdoc/>
    public async Task Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at)
    {
        var ids = futureIds.Select(id => id.Value.ToString()).ToArray();
        if (ids.Length == 0)
        {
            return;
        }

        await using var scope = await database.Namespace(eventStore, @namespace);

        // One statement, only rows still parked: rows removed concurrently simply match nothing.
        await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => (f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState) && ids.Contains(f.Id))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(f => f.State, f => f.State == ProjectionFutureEntity.ParkedReferenceState
                    ? ProjectionFutureEntity.PendingReferenceState : (int?)null)
                .SetProperty(f => f.ParkedAt, (DateTimeOffset?)null)
                .SetProperty(f => f.ParkReason, (string?)null)
                .SetProperty(f => f.Created, at));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedProjectionFuture>> GetParked(ProjectionId projectionId, int skip, int take)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => (f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState))
            .OrderBy(f => f.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return entities
            .Select(entity => new ParkedProjectionFuture(
                ProjectionFuturesConverters.ToProjectionFuture(entity, jsonSerializerOptions),
                new ParkReason(entity.ParkReason ?? string.Empty),
                entity.ParkedAt ?? entity.Created))
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task<int> CountParked(ProjectionId projectionId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        return await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .CountAsync(f => (f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedFutureReference>> GetParkedIdsForEvent(ProjectionId projectionId, EventSequenceNumber sequenceNumber)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var sequence = sequenceNumber.Value;
        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => (f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState) && f.EventSequenceNumber == sequence)
            .Select(f => new { f.Id, f.EventTypeId, f.EventTypeGeneration })
            .ToListAsync();

        return entities
            .Select(entity => new ParkedFutureReference(new ProjectionFutureId(Guid.Parse(entity.Id)), new EventType(entity.EventTypeId, entity.EventTypeGeneration)))
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var path = parentPath.Path;
        var hash = ProjectionFutureParentKeyHash.Compute(path, canonicalKey);
        var forProjection = scope.DbContext.ProjectionFutures
            .AsNoTracking()
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => f.State == null || f.State == 0 || f.State == ProjectionFutureEntity.PendingReferenceState);
        var indexed = forProjection.Where(f => f.ParentKeyHash == hash && f.CanonicalParentKey != null);

        // A null hash means no canonical key; filtering on it lets the (ProjectionId, ParentKeyHash) index seek.
        var legacy = forProjection.Where(f => f.ParentKeyHash == null && f.CanonicalParentKey == null && f.ParentPath == path);
        var candidates = await indexed.Concat(legacy).ToListAsync();

        // Recheck the strings after the hash lookup; SQL collation may also differ from ordinal equality.
        return candidates
            .Where(f => f.ParentPath == path && (f.CanonicalParentKey is null || f.CanonicalParentKey == canonicalKey))
            .Select(f => ProjectionFuturesConverters.ToProjectionFuture(f, jsonSerializerOptions))
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task Remove(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entity = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .FirstOrDefaultAsync(f => f.Id == futureId.Value.ToString());

        if (entity is not null)
        {
            scope.DbContext.ProjectionFutures.Remove(entity);
            await scope.DbContext.SaveChangesAsync();
        }
    }

    /// <inheritdoc/>
    public async Task RemoveAllForProjection(ProjectionId projectionId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .ToListAsync();

        if (entities.Count > 0)
        {
            scope.DbContext.ProjectionFutures.RemoveRange(entities);
            await scope.DbContext.SaveChangesAsync();
        }
    }
}
