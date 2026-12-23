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
    readonly Dictionary<EventSequenceNumber, int> _bySequence = [];
    readonly Dictionary<(EventSequenceNumber SequenceNumber, EventType EventType), int> _bySequenceAndType = [];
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

    static void Decrement<TKey>(Dictionary<TKey, int> counts, TKey key)
        where TKey : notnull
    {
        if (!counts.TryGetValue(key, out var count))
        {
            return;
        }

        if (count <= 1)
        {
            counts.Remove(key);
            return;
        }

        counts[key] = count - 1;
    }

    async Task<int> AddFuture(ProjectionFuture future, bool pinned)
    {
        if (future.IsReference && !RefreshReferenceVisibility())
        {
            // A membership change between the writer and this grain must not persist a reference below the floor.
            throw new InvalidOperationException("The cluster cannot store projection future references yet.");
        }

        EnsureIndexes();
        var sequenceNumber = future.Event.Context.SequenceNumber;
        var isDuplicate = pinned
            ? _bySequenceAndType.ContainsKey((sequenceNumber, future.Event.Context.EventType))
            : _bySequence.ContainsKey(sequenceNumber);
        if (isDuplicate)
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
        _bySequence.Clear();
        _bySequenceAndType.Clear();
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
        Decrement(_bySequence, future.Event.Context.SequenceNumber);
        Decrement(_bySequenceAndType, (future.Event.Context.SequenceNumber, future.Event.Context.EventType));
        _indexedCount = State.Futures.Count;
    }

    void AddToIndexes(ProjectionFuture future)
    {
        _byId.TryAdd(future.Id, future);
        var context = future.Event.Context;
        _bySequence[context.SequenceNumber] = _bySequence.GetValueOrDefault(context.SequenceNumber) + 1;
        var pair = (context.SequenceNumber, context.EventType);
        _bySequenceAndType[pair] = _bySequenceAndType.GetValueOrDefault(pair) + 1;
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
