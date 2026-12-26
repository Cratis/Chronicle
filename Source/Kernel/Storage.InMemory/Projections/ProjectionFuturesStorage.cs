// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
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
    readonly ConcurrentDictionary<ProjectionId, ConcurrentDictionary<ProjectionFutureId, Parking>> _parked = new();

    /// <summary>A future and its parking are two entries, so every member takes the gate to see and change them together.</summary>
    readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task Save(ProjectionId projectionId, ProjectionFuture future)
    {
        lock (_gate)
        {
            if (!IsStripped(projectionId, future.Id))
            {
                _futures.GetOrAdd(projectionId, _ => new())[future.Id] = future;
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetForProjection(ProjectionId projectionId)
    {
        lock (_gate)
        {
            return Task.FromResult<IEnumerable<ProjectionFuture>>(
                _futures.TryGetValue(projectionId, out var futures)
                    ? futures.Values.Where(future => !IsParked(projectionId, future.Id)).ToArray()
                    : []);
        }
    }

    /// <inheritdoc/>
    public Task<int> Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        lock (_gate)
        {
            return Task.FromResult(
                Find(projectionId, futureId) is not null &&
                _parked.GetOrAdd(projectionId, _ => new()).TryAdd(futureId, new(reason, at, false))
                    ? 1
                    : 0);
        }
    }

    /// <inheritdoc/>
    public Task<int> Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at)
    {
        var ids = futureIds.ToArray();
        var readmitted = 0;
        lock (_gate)
        {
            foreach (var futureId in ids)
            {
                if (IsParked(projectionId, futureId) && !IsStripped(projectionId, futureId) && Find(projectionId, futureId) is { } future)
                {
                    _parked[projectionId].TryRemove(futureId, out _);
                    _futures[projectionId][futureId] = future with { Created = at };
                    readmitted++;
                }
            }
        }

        return Task.FromResult(readmitted);
    }

    /// <inheritdoc/>
    public Task<int> ConvertToReference(ProjectionId projectionId, ProjectionFuture reference)
    {
        ProjectionFutureReferenceHasNoEventSequence.ThrowIfMissing(projectionId, reference);
        lock (_gate)
        {
            if (Find(projectionId, reference.Id) is not { IsReference: false } future || IsStripped(projectionId, reference.Id))
            {
                return Task.FromResult(0);
            }

            _futures[projectionId][reference.Id] = WithoutPersonalContent(reference, reference.Event.Context.EventSourceId) with
            {
                IsReference = true,
                Created = future.Created
            };
            return Task.FromResult(1);
        }
    }

    /// <inheritdoc/>
    public Task<int> StripAndPark(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        lock (_gate)
        {
            if (Find(projectionId, futureId) is not { IsReference: false } future || IsStripped(projectionId, futureId))
            {
                return Task.FromResult(0);
            }

            var parked = _parked.GetOrAdd(projectionId, _ => new());
            var parkedAt = parked.TryGetValue(futureId, out var parking) ? parking.At : at;
            _futures[projectionId][futureId] = WithoutPersonalContent(future, EventSourceId.Unspecified);
            parked[futureId] = new(reason, parkedAt, true);
            return Task.FromResult(1);
        }
    }

    /// <inheritdoc/>
    public Task<StoredFutureSubject?> GetStoredSubject(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        lock (_gate)
        {
            if (Find(projectionId, futureId) is not { } future)
            {
                return Task.FromResult<StoredFutureSubject?>(null);
            }

            // Neither a reference nor a stripped future keeps the context of its event; what is there is a placeholder.
            var context = future.IsReference || IsStripped(projectionId, futureId) ? null : future.Event.Context;
            return Task.FromResult<StoredFutureSubject?>(StoredFutureSubject.From(context, future.Event.Context.EventSourceId));
        }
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
    public Task<IEnumerable<ParkedFutureScanEntry>> GetParkedAfter(ProjectionId projectionId, ProjectionFutureId? after, int take)
    {
        lock (_gate)
        {
            return Task.FromResult<IEnumerable<ParkedFutureScanEntry>>(
                _futures.TryGetValue(projectionId, out var futures) && _parked.TryGetValue(projectionId, out var parked)
                    ? parked.Keys
                        .Where(id => (after is null || id.Value.CompareTo(after.Value) > 0) && futures.ContainsKey(id))
                        .OrderBy(id => id.Value)
                        .Take(take)
                        .Select(id => new ParkedFutureScanEntry(id, futures[id].Event.Context.SequenceNumber, !futures[id].IsReference && !parked[id].Stripped))
                        .ToArray()
                    : []);
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ParkedProjectionFuture>> GetParkedByIds(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds)
    {
        var ids = futureIds.ToHashSet();
        return Task.FromResult<IEnumerable<ParkedProjectionFuture>>(ParkedFutures(projectionId).Where(parked => ids.Contains(parked.Future.Id)).ToArray());
    }

    /// <inheritdoc/>
    public Task<DateTimeOffset?> GetOldestParkedAt(ProjectionId projectionId) =>
        Task.FromResult(ParkedFutures(projectionId).Min(parked => (DateTimeOffset?)parked.ParkedAt));

    /// <inheritdoc/>
    public Task<int> CountParked(ProjectionId projectionId) => Task.FromResult(ParkedFutures(projectionId).Length);

    /// <inheritdoc/>
    public Task<IEnumerable<ParkedFutureReference>> GetParkedIdsForEvent(ProjectionId projectionId, EventSequenceNumber sequenceNumber)
    {
        lock (_gate)
        {
            return Task.FromResult<IEnumerable<ParkedFutureReference>>(
                ParkedFutures(projectionId)
                    .Where(parked => parked.Future.Event.Context.SequenceNumber == sequenceNumber)
                    .Select(parked =>
                    {
                        var isStripped = IsStripped(projectionId, parked.Future.Id);
                        return new ParkedFutureReference(
                            parked.Future.Id,
                            parked.Future.Event.Context.EventType,
                            parked.Future.EventSequenceId,
                            parked.Future.IsReference,
                            isStripped ? null : parked.Future.Event.Context.EventSourceId,
                            isStripped);
                    })
                    .ToArray());
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey)
    {
        lock (_gate)
        {
            return Task.FromResult<IEnumerable<ProjectionFuture>>(
                _futures.TryGetValue(projectionId, out var futures)
                    ? futures.Values.Where(future => future.ParentPath.Path == parentPath.Path &&
                        (future.CanonicalParentKey is null || future.CanonicalParentKey == canonicalKey) &&
                        !IsParked(projectionId, future.Id)).ToArray()
                    : []);
        }
    }

    /// <inheritdoc/>
    public Task Remove(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        lock (_gate)
        {
            if (_futures.TryGetValue(projectionId, out var futures))
            {
                futures.TryRemove(futureId, out _);
            }

            if (_parked.TryGetValue(projectionId, out var parked))
            {
                parked.TryRemove(futureId, out _);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveAllForProjection(ProjectionId projectionId)
    {
        lock (_gate)
        {
            _futures.TryRemove(projectionId, out _);
            _parked.TryRemove(projectionId, out _);
        }

        return Task.CompletedTask;
    }

    static ProjectionFuture WithoutPersonalContent(ProjectionFuture future, EventSourceId eventSourceId) => future with
    {
        Event = new AppendedEvent(
            EventContext.Empty with
            {
                SequenceNumber = future.Event.Context.SequenceNumber,
                EventType = future.Event.Context.EventType,
                EventSourceId = eventSourceId
            },
            new ExpandoObject()),
        ParentKey = new Key(null!, ArrayIndexers.NoIndexers),
        CanonicalParentKey = null
    };

    ProjectionFuture? Find(ProjectionId projectionId, ProjectionFutureId futureId) =>
        _futures.TryGetValue(projectionId, out var futures) && futures.TryGetValue(futureId, out var future) ? future : null;

    bool IsParked(ProjectionId projectionId, ProjectionFutureId futureId) =>
        _parked.TryGetValue(projectionId, out var parked) && parked.ContainsKey(futureId);

    bool IsStripped(ProjectionId projectionId, ProjectionFutureId futureId) =>
        _parked.TryGetValue(projectionId, out var parked) && parked.TryGetValue(futureId, out var parking) && parking.Stripped;

    ParkedProjectionFuture[] ParkedFutures(ProjectionId projectionId)
    {
        lock (_gate)
        {
            return _futures.TryGetValue(projectionId, out var futures) && _parked.TryGetValue(projectionId, out var parked)
                ? parked
                    .Select(entry => futures.TryGetValue(entry.Key, out var future) ? new ParkedProjectionFuture(future, entry.Value.Reason, entry.Value.At) : null)
                    .OfType<ParkedProjectionFuture>()
                    .ToArray()
                : [];
        }
    }

    sealed record Parking(ParkReason Reason, DateTimeOffset At, bool Stripped);
}
