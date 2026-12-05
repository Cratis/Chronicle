// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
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
            await scope.DbContext.SaveChangesAsync();
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionFuture>> GetForProjection(ProjectionId projectionId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entities = await scope.DbContext.ProjectionFutures
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value)
            .ToListAsync();

        return entities.Select(entity => ProjectionFuturesConverters.ToProjectionFuture(entity, jsonSerializerOptions)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var path = parentPath.Path;
        var hash = ProjectionFutureParentKeyHash.Compute(path, canonicalKey);
        var forProjection = scope.DbContext.ProjectionFutures
            .AsNoTracking()
            .WhereExact(scope.DbContext, f => f.ProjectionId, projectionId.Value);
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
