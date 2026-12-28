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

        var entity = ProjectionFuturesConverters.ToEntity(projectionId, future, jsonSerializerOptions);
        if (await UpdateStored(scope.DbContext, projectionId, entity) > 0)
        {
            return;
        }

        // Insert only, never an upsert: a row parked or stripped since the update above must not be overwritten.
        scope.DbContext.ProjectionFutures.Add(entity);
        try
        {
            await scope.DbContext.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.IsUniqueViolation())
        {
            // The row is stripped and stays as it is, or another writer stored it after the update found nothing.
            var isStripped = await Row(scope.DbContext, projectionId, future.Id)
                .AnyAsync(f => f.State == ProjectionFutureEntity.ParkedState && f.EventSequenceId == ProjectionFutureEntity.StrippedEventSequenceId);
            if (!isStripped && await UpdateStored(scope.DbContext, projectionId, entity) == 0)
            {
                throw;
            }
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
    public async Task<int> Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        // Update only, in one statement: a future that is gone (or removed concurrently) matches no row and stays gone.
        return await Row(scope.DbContext, projectionId, futureId)
            .Where(f => f.State == null || f.State == 0 || f.State == ProjectionFutureEntity.PendingReferenceState)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(f => f.State, f => f.State == ProjectionFutureEntity.PendingReferenceState
                    ? ProjectionFutureEntity.ParkedReferenceState
                    : ProjectionFutureEntity.ParkedState)
                .SetProperty(f => f.ParkedAt, at)
                .SetProperty(f => f.ParkReason, reason.Value));
    }

    /// <inheritdoc/>
    public async Task<int> Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at)
    {
        var ids = futureIds.Select(id => id.Value.ToString()).ToArray();
        if (ids.Length == 0)
        {
            return 0;
        }

        await using var scope = await database.Namespace(eventStore, @namespace);

        // One statement, only rows still parked: rows removed concurrently simply match nothing.
        return await NotStripped(scope.DbContext.ProjectionFutures.WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value))
            .Where(f => (f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState) && ids.Contains(f.Id))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(f => f.State, f => f.State == ProjectionFutureEntity.ParkedReferenceState ? ProjectionFutureEntity.PendingReferenceState : null)
                .SetProperty(f => f.ParkedAt, (DateTimeOffset?)null)
                .SetProperty(f => f.ParkReason, (string?)null)
                .SetProperty(f => f.Created, at));
    }

    /// <inheritdoc/>
    public async Task<int> ConvertToReference(ProjectionId projectionId, ProjectionFuture reference)
    {
        ProjectionFutureReferenceHasNoEventSequence.ThrowIfMissing(projectionId, reference);
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entity = ProjectionFuturesConverters.ToEntity(projectionId, reference with { IsReference = true }, jsonSerializerOptions);

        // The reference replaces every value that holds event content in the same statement that marks it as a reference.
        return await Inline(Row(scope.DbContext, projectionId, reference.Id))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(f => f.State, f => f.State == ProjectionFutureEntity.ParkedState
                    ? ProjectionFutureEntity.ParkedReferenceState
                    : ProjectionFutureEntity.PendingReferenceState)
                .SetProperty(f => f.EventSequenceId, entity.EventSequenceId)
                .SetProperty(f => f.EventSequenceNumber, entity.EventSequenceNumber)
                .SetProperty(f => f.EventTypeId, entity.EventTypeId)
                .SetProperty(f => f.EventTypeGeneration, entity.EventTypeGeneration)
                .SetProperty(f => f.EventSourceId, entity.EventSourceId)
                .SetProperty(f => f.EventContentJson, entity.EventContentJson)
                .SetProperty(f => f.EventContextJson, entity.EventContextJson)
                .SetProperty(f => f.ParentPath, entity.ParentPath)
                .SetProperty(f => f.ChildPath, entity.ChildPath)
                .SetProperty(f => f.IdentifiedByProperty, entity.IdentifiedByProperty)
                .SetProperty(f => f.ParentIdentifiedByProperty, entity.ParentIdentifiedByProperty)
                .SetProperty(f => f.ParentKeyJson, entity.ParentKeyJson)
                .SetProperty(f => f.CanonicalParentKey, entity.CanonicalParentKey)
                .SetProperty(f => f.ParentKeyHash, entity.ParentKeyHash));
    }

    /// <inheritdoc/>
    public async Task<int> StripAndPark(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        return await Inline(Row(scope.DbContext, projectionId, futureId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(f => f.State, ProjectionFutureEntity.ParkedState)
                .SetProperty(f => f.ParkedAt, f => f.State == ProjectionFutureEntity.ParkedState ? f.ParkedAt : at)
                .SetProperty(f => f.ParkReason, reason.Value)
                .SetProperty(f => f.EventSequenceId, ProjectionFutureEntity.StrippedEventSequenceId)
                .SetProperty(f => f.EventSourceId, string.Empty)
                .SetProperty(f => f.EventContentJson, "{}")
                .SetProperty(f => f.EventContextJson, (string?)null)
                .SetProperty(f => f.ParentKeyJson, "null")
                .SetProperty(f => f.CanonicalParentKey, (string?)null)
                .SetProperty(f => f.ParentKeyHash, (string?)null));
    }

    /// <inheritdoc/>
    public async Task<StoredFutureSubject?> GetStoredSubject(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var row = await Row(scope.DbContext, projectionId, futureId)
            .Select(f => new { f.EventSourceId, f.EventContextJson })
            .FirstOrDefaultAsync();
        if (row is null)
        {
            return null;
        }

        var context = row.EventContextJson is null ? null : JsonSerializer.Deserialize<EventContext>(row.EventContextJson, jsonSerializerOptions);
        return StoredFutureSubject.From(context, new EventSourceId(row.EventSourceId));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedProjectionFuture>> GetParked(ProjectionId projectionId, int skip, int take)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState)
            .OrderBy(f => f.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return entities.Select(ToParkedFuture).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedFutureScanEntry>> GetParkedAfter(ProjectionId projectionId, ProjectionFutureId? after, int take)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var parked = scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState);
        if (after is not null)
        {
            // The database compares and sorts the identifiers with the same collation, so the pages follow each other.
            var last = after.Value.ToString();
            parked = parked.Where(f => string.Compare(f.Id, last) > 0);
        }

        var entities = await parked
            .OrderBy(f => f.Id)
            .Take(take)
            .Select(f => new { f.Id, f.EventSequenceNumber, f.State, f.EventSequenceId })
            .ToListAsync();

        return entities.Select(row => new ParkedFutureScanEntry(
            new ProjectionFutureId(Guid.Parse(row.Id)),
            new EventSequenceNumber(row.EventSequenceNumber),
            row.State == ProjectionFutureEntity.ParkedState && row.EventSequenceId is not ProjectionFutureEntity.StrippedEventSequenceId)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedProjectionFuture>> GetParkedByIds(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds)
    {
        var ids = futureIds.Select(id => id.Value.ToString()).ToArray();
        if (ids.Length == 0)
        {
            return [];
        }

        await using var scope = await database.Namespace(eventStore, @namespace);

        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => (f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState) && ids.Contains(f.Id))
            .ToListAsync();

        return entities.Select(ToParkedFuture).ToArray();
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset?> GetOldestParkedAt(ProjectionId projectionId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var timestamps = scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState)
            .Select(f => f.ParkedAt);

        // SQLite cannot compare DateTimeOffset values, so only the timestamps are read and compared here.
        return scope.DbContext.Database.IsSqlite()
            ? (await timestamps.ToListAsync()).Min()
            : await timestamps.MinAsync();
    }

    /// <inheritdoc/>
    public async Task<int> CountParked(ProjectionId projectionId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        return await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .CountAsync(f => f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedFutureReference>> GetParkedIdsForEvent(ProjectionId projectionId, EventSequenceNumber sequenceNumber)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var sequence = sequenceNumber.Value;
        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .Where(f => (f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState) && f.EventSequenceNumber == sequence)
            .Select(f => new { f.Id, f.EventTypeId, f.EventTypeGeneration, f.EventSequenceId, f.EventSourceId, f.State })
            .ToListAsync();

        return entities
            .Select(entity =>
            {
                var isStripped = entity.EventSequenceId is ProjectionFutureEntity.StrippedEventSequenceId;
                return new ParkedFutureReference(
                    new ProjectionFutureId(Guid.Parse(entity.Id)),
                    new EventType(entity.EventTypeId, entity.EventTypeGeneration),
                    entity.EventSequenceId is { Length: > 0 } eventSequenceId ? new(eventSequenceId) : null,
                    ProjectionFutureEntity.IsReference(entity.State),
                    isStripped ? null : new EventSourceId(entity.EventSourceId),
                    isStripped);
            })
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

    static IQueryable<ProjectionFutureEntity> Row(NamespaceDbContext context, ProjectionId projectionId, ProjectionFutureId futureId)
    {
        var id = futureId.Value.ToString();
        return context.ProjectionFutures.WhereExact(context, f => f.ProjectionId, projectionId.Value).Where(f => f.Id == id);
    }

    static IQueryable<ProjectionFutureEntity> NotStripped(IQueryable<ProjectionFutureEntity> rows) =>
        rows.Where(f => f.State == null || f.State != ProjectionFutureEntity.ParkedState ||
            f.EventSequenceId == null || f.EventSequenceId != ProjectionFutureEntity.StrippedEventSequenceId);

    static IQueryable<ProjectionFutureEntity> Inline(IQueryable<ProjectionFutureEntity> rows) =>
        NotStripped(rows).Where(f => f.State == null || f.State == 0 || f.State == ProjectionFutureEntity.ParkedState);

    static Task<int> UpdateStored(NamespaceDbContext context, ProjectionId projectionId, ProjectionFutureEntity entity)
    {
        var isReference = ProjectionFutureEntity.IsReference(entity.State);
        int? pendingState = isReference ? ProjectionFutureEntity.PendingReferenceState : null;
        int? parkedState = isReference ? ProjectionFutureEntity.ParkedReferenceState : ProjectionFutureEntity.ParkedState;

        // One statement decides from the stored state whether the row stays parked, so saving cannot undo a concurrent parking.
        return NotStripped(context.ProjectionFutures.WhereExact(context, f => f.ProjectionId, projectionId.Value))
            .Where(f => f.Id == entity.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(f => f.State, f => f.State == ProjectionFutureEntity.ParkedState || f.State == ProjectionFutureEntity.ParkedReferenceState ? parkedState : pendingState)
                .SetProperty(f => f.EventSequenceId, entity.EventSequenceId)
                .SetProperty(f => f.EventSequenceNumber, entity.EventSequenceNumber)
                .SetProperty(f => f.EventTypeId, entity.EventTypeId)
                .SetProperty(f => f.EventTypeGeneration, entity.EventTypeGeneration)
                .SetProperty(f => f.EventSourceId, entity.EventSourceId)
                .SetProperty(f => f.EventContentJson, entity.EventContentJson)
                .SetProperty(f => f.EventContextJson, entity.EventContextJson)
                .SetProperty(f => f.ParentPath, entity.ParentPath)
                .SetProperty(f => f.ChildPath, entity.ChildPath)
                .SetProperty(f => f.IdentifiedByProperty, entity.IdentifiedByProperty)
                .SetProperty(f => f.ParentIdentifiedByProperty, entity.ParentIdentifiedByProperty)
                .SetProperty(f => f.ParentKeyJson, entity.ParentKeyJson)
                .SetProperty(f => f.CanonicalParentKey, entity.CanonicalParentKey)
                .SetProperty(f => f.ParentKeyHash, entity.ParentKeyHash)
                .SetProperty(f => f.Created, entity.Created));
    }

    ParkedProjectionFuture ToParkedFuture(ProjectionFutureEntity entity) => new(
        ProjectionFuturesConverters.ToProjectionFuture(entity, jsonSerializerOptions),
        new ParkReason(entity.ParkReason ?? string.Empty),
        entity.ParkedAt ?? entity.Created);
}
