// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Storage.InMemory.Projections;

/// <summary>
/// Represents an in-memory implementation of <see cref="IProjectionFuturesStorage"/>.
/// </summary>
public sealed class ProjectionFuturesStorage : IProjectionFuturesStorage
{
    readonly ConcurrentDictionary<ProjectionId, ConcurrentDictionary<ProjectionFutureId, ProjectionFuture>> _futures = new();
    readonly ConcurrentDictionary<ProjectionId, ConcurrentDictionary<ProjectionFutureId, (ParkReason Reason, DateTimeOffset At)>> _parked = new();

    /// <inheritdoc/>
    public Task Save(ProjectionId projectionId, ProjectionFuture future)
    {
        var futures = _futures.GetOrAdd(projectionId, _ => new());
        futures[future.Id] = future;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetForProjection(ProjectionId projectionId) =>
        Task.FromResult<IEnumerable<ProjectionFuture>>(
            _futures.TryGetValue(projectionId, out var futures)
                ? futures.Values.Where(future => !IsParked(projectionId, future.Id)).ToArray()
                : []);

    /// <inheritdoc/>
    public Task Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        if (_futures.TryGetValue(projectionId, out var futures) && futures.ContainsKey(futureId))
        {
            _parked.GetOrAdd(projectionId, _ => new())[futureId] = (reason, at);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at)
    {
        if (_futures.TryGetValue(projectionId, out var futures) && _parked.TryGetValue(projectionId, out var parked))
        {
            foreach (var futureId in futureIds)
            {
                if (parked.TryRemove(futureId, out _) && futures.TryGetValue(futureId, out var future))
                {
                    futures.TryUpdate(futureId, future with { Created = at }, future);
                }
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ParkedProjectionFuture>> GetParked(ProjectionId projectionId, int skip, int take) =>
        Task.FromResult<IEnumerable<ParkedProjectionFuture>>(
            ParkedFutures(projectionId)
                .OrderBy(parked => parked.Future.Id.Value)
                .Skip(skip)
                .Take(take)
                .ToArray());

    /// <inheritdoc/>
    public Task<int> CountParked(ProjectionId projectionId) => Task.FromResult(ParkedFutures(projectionId).Length);

    /// <inheritdoc/>
    public Task<IEnumerable<ParkedFutureReference>> GetParkedIdsForEvent(ProjectionId projectionId, EventSequenceNumber sequenceNumber) =>
        Task.FromResult<IEnumerable<ParkedFutureReference>>(
            ParkedFutures(projectionId)
                .Where(parked => parked.Future.Event.Context.SequenceNumber == sequenceNumber)
                .Select(parked => new ParkedFutureReference(parked.Future.Id, parked.Future.Event.Context.EventType))
                .ToArray());

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey) =>
        Task.FromResult<IEnumerable<ProjectionFuture>>(
            _futures.TryGetValue(projectionId, out var futures)
                ? futures.Values.Where(future => future.ParentPath.Path == parentPath.Path &&
                    (future.CanonicalParentKey is null || future.CanonicalParentKey == canonicalKey) &&
                    !IsParked(projectionId, future.Id)).ToArray()
                : []);

    /// <inheritdoc/>
    public Task Remove(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        if (_futures.TryGetValue(projectionId, out var futures))
        {
            futures.TryRemove(futureId, out _);
        }

        if (_parked.TryGetValue(projectionId, out var parked))
        {
            parked.TryRemove(futureId, out _);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveAllForProjection(ProjectionId projectionId)
    {
        _futures.TryRemove(projectionId, out _);
        _parked.TryRemove(projectionId, out _);
        return Task.CompletedTask;
    }

    bool IsParked(ProjectionId projectionId, ProjectionFutureId futureId) =>
        _parked.TryGetValue(projectionId, out var parked) && parked.ContainsKey(futureId);

    ParkedProjectionFuture[] ParkedFutures(ProjectionId projectionId) =>
        _futures.TryGetValue(projectionId, out var futures) && _parked.TryGetValue(projectionId, out var parked)
            ? parked
                .Select(entry => futures.TryGetValue(entry.Key, out var future) ? new ParkedProjectionFuture(future, entry.Value.Reason, entry.Value.At) : null)
                .OfType<ParkedProjectionFuture>()
                .ToArray()
            : [];
}
