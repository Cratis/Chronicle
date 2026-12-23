// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Providers;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionFutures"/>.
/// </summary>
/// <param name="metrics">The futures metrics recorder.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ProjectionFutures)]
public class ProjectionFutures(ProjectionFuturesMetrics? metrics = null) : Grain<ProjectionFuturesState>, IProjectionFutures
{
    readonly Guid _activation = Guid.NewGuid();
    readonly Dictionary<ProjectionFutureId, ProjectionFuture> _byId = [];
    readonly Dictionary<EventSequenceNumber, List<ProjectionFuture>> _bySequenceNumber = [];
    ProjectionFuturesKey? _metricsKey;
    IList<ProjectionFuture>? _indexed;
    int _indexedCount;
    long _version;
    bool _referencesVisible;

    ProjectionFuturesKey MetricsKey => _metricsKey ??= ProjectionFuturesKey.Parse(this.GetPrimaryKeyString());

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetFutures() =>
        Task.FromResult(VisibleFutures());

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionFuture>> GetFuturesAwaiting(PropertyPath parentPath, Key parentKey, string? canonicalParentKey)
    {
        var key = MetricsKey;
        var storage = ServiceProvider.GetRequiredService<IStorage>();
        var futures = storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).ProjectionFutures;
        var persisted = canonicalParentKey is null
            ? await futures.GetForProjection(key.ProjectionId)
            : await futures.GetAwaiting(key.ProjectionId, parentPath, canonicalParentKey);

        EnsureIndexes();
        var adopted = false;
        foreach (var future in persisted.Where(future => !_byId.ContainsKey(future.Id)))
        {
            // Persisted by another activation: hold it so ResolveFuture can remove it.
            var withContext = WithKeyContext(future, key);
            State.Futures.Add(withContext);
            Index(withContext);
            adopted = true;
        }

        if (adopted)
        {
            _version++;
        }

        return VisibleFutures()
            .Where(future => future.ParentPath.Path == parentPath.Path &&
                (future.IsReference || KeyValueEquality.AreEqual(parentKey.Value, future.ParentKey.Value)))
            .ToArray();
    }

    /// <inheritdoc/>
    public Task<ProjectionFuturesSnapshot> GetFuturesIfChanged(ProjectionFuturesStamp? known)
    {
        var visible = VisibleFutures();
        var stamp = new ProjectionFuturesStamp(_activation, _version);
        return Task.FromResult(new ProjectionFuturesSnapshot(stamp, stamp == known ? null : visible, visible.Count()));
    }

    /// <inheritdoc/>
    public Task<int> AddFuture(ProjectionFuture future) => AddFuture(future, pinned: false);

    /// <inheritdoc/>
    public Task<int> AddPinnedFuture(ProjectionFuture future) => AddFuture(future, pinned: true);

    /// <inheritdoc/>
    public async Task ResolveFuture(ProjectionFutureId futureId)
    {
        EnsureIndexes();
        _byId.TryGetValue(futureId, out var future);
        var previousState = State;
        if (future is not null)
        {
            State.ResolvedFutures.Add(future);
        }

        try
        {
            await WriteStateAsync();
            if (future is not null)
            {
                State.Futures.Remove(future);
                Unindex(future);
                _version++;
            }
        }
        catch
        {
            State = previousState;
            throw;
        }
        finally
        {
            State.ResolvedFutures.Clear();
        }

        if (future is not null)
        {
            Record(static (recorder, key, futures) => recorder.Resolved(key, futures));
        }
    }

    static ProjectionFuture WithKeyContext(ProjectionFuture future, ProjectionFuturesKey key) => future with
    {
        Event = future.Event with
        {
            Context = future.Event.Context with
            {
                EventStore = key.EventStore,
                Namespace = key.Namespace
            }
        }
    };

    /// <summary>
    /// Checks whether two futures with the same sequence number can be for the same event. The form that holds its event does not
    /// persist its sequence, so such a future without one counts as the same event, as it did before references existed.
    /// </summary>
    /// <param name="left">The first future.</param>
    /// <param name="right">The second future.</param>
    /// <returns>True when the sequences are equal or one of them is not known; otherwise false.</returns>
    static bool CanBeFromSameSequence(ProjectionFuture left, ProjectionFuture right) =>
        (left.EventSequenceId is null && !left.IsReference) ||
        (right.EventSequenceId is null && !right.IsReference) ||
        left.EventSequenceId == right.EventSequenceId;

    async Task<int> AddFuture(ProjectionFuture future, bool pinned)
    {
        if (future.IsReference && !RefreshReferenceVisibility())
        {
            // A membership change between the writer and this grain must not persist a reference below the floor.
            throw new ProjectionFutureReferencesNotSupportedByCluster();
        }

        EnsureIndexes();
        if (IsDuplicate(future, pinned))
        {
            return State.Futures.Count;
        }

        var previousState = State;
        State.AddedFutures.Add(future);
        try
        {
            await WriteStateAsync();
            State.Futures.Add(future);
            Index(future);
            _version++;
        }
        catch
        {
            State = previousState;
            throw;
        }
        finally
        {
            State.AddedFutures.Clear();
        }

        Record(static (recorder, key, futures) => recorder.Stored(key, futures));
        return State.Futures.Count;
    }

    bool IsDuplicate(ProjectionFuture future, bool pinned) =>
        _bySequenceNumber.TryGetValue(future.Event.Context.SequenceNumber, out var existing) &&
        existing.Exists(other =>
            (!pinned || other.Event.Context.EventType == future.Event.Context.EventType) && CanBeFromSameSequence(other, future));

    bool RefreshReferenceVisibility()
    {
        var visible = ProjectionFutureReferenceFloor.IsReached(ServiceProvider.GetService<IClusterReleases>());
        if (_referencesVisible != visible)
        {
            _referencesVisible = visible;
            _version++;
        }

        return visible;
    }

    IEnumerable<ProjectionFuture> VisibleFutures() => RefreshReferenceVisibility()
        ? State.Futures
        : State.Futures.Where(future => !future.IsReference).ToArray();

    void EnsureIndexes()
    {
        if (ReferenceEquals(_indexed, State.Futures) && _indexedCount == State.Futures.Count)
        {
            return;
        }

        _byId.Clear();
        _bySequenceNumber.Clear();
        foreach (var future in State.Futures)
        {
            AddToIndexes(future);
        }

        _indexed = State.Futures;
        _indexedCount = State.Futures.Count;
    }

    void Index(ProjectionFuture future)
    {
        AddToIndexes(future);
        _indexedCount = State.Futures.Count;
    }

    void Unindex(ProjectionFuture future)
    {
        _byId.Remove(future.Id);
        var sequenceNumber = future.Event.Context.SequenceNumber;
        if (_bySequenceNumber.TryGetValue(sequenceNumber, out var futures))
        {
            futures.Remove(future);
            if (futures.Count == 0)
            {
                _bySequenceNumber.Remove(sequenceNumber);
            }
        }

        _indexedCount = State.Futures.Count;
    }

    void AddToIndexes(ProjectionFuture future)
    {
        _byId.TryAdd(future.Id, future);
        var sequenceNumber = future.Event.Context.SequenceNumber;
        if (!_bySequenceNumber.TryGetValue(sequenceNumber, out var futures))
        {
            futures = [];
            _bySequenceNumber[sequenceNumber] = futures;
        }

        futures.Add(future);
    }

    void Record(Action<ProjectionFuturesMetrics, ProjectionFuturesKey, IEnumerable<ProjectionFuture>> record)
    {
        if (metrics is null)
        {
            return;
        }

        try
        {
            record(metrics, MetricsKey, State.Futures);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Metrics are observation only and must not fail a persisted change.
        }
    }
}
