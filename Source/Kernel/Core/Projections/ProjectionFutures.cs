// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.Providers;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionFutures"/>.
/// </summary>
/// <param name="metrics">The futures metrics recorder.</param>
/// <param name="options">The Chronicle configuration.</param>
/// <param name="timeProvider">The clock used for parking and re-admission.</param>
/// <param name="logger">The logger.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ProjectionFutures)]
public partial class ProjectionFutures(
    ProjectionFuturesMetrics? metrics = null,
    IOptions<ChronicleOptions>? options = null,
    TimeProvider? timeProvider = null,
    ILogger<ProjectionFutures>? logger = null) : Grain<ProjectionFuturesState>, IProjectionFutures
{
    readonly Configuration.ProjectionFutures _options = options?.Value?.ReadModels.Futures ?? new();
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    readonly ILogger<ProjectionFutures> _logger = logger ?? NullLogger<ProjectionFutures>.Instance;
    readonly Guid _activation = Guid.NewGuid();
    readonly Dictionary<ProjectionFutureId, ProjectionFuture> _byId = [];
    readonly Dictionary<EventSequenceNumber, List<ProjectionFuture>> _bySequenceNumber = [];
    ProjectionFuturesKey? _metricsKey;
    IList<ProjectionFuture>? _indexed;
    int _indexedCount;
    long _version;

    ProjectionFuturesKey MetricsKey => _metricsKey ??= ProjectionFuturesKey.Parse(this.GetPrimaryKeyString());

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetFutures() =>
        Task.FromResult<IEnumerable<ProjectionFuture>>(FuturesWithoutReferences());

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetFuturesWithReferences() =>
        Task.FromResult<IEnumerable<ProjectionFuture>>(State.Futures);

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

        return FuturesWithoutReferences()
            .Where(future => future.ParentPath.Path == parentPath.Path && KeyValueEquality.AreEqual(parentKey.Value, future.ParentKey.Value))
            .ToArray();
    }

    /// <inheritdoc/>
    public Task<ProjectionFuturesSnapshot> GetFuturesIfChanged(ProjectionFuturesStamp? known) =>
        Task.FromResult(SnapshotIfChanged(known, FuturesWithoutReferences()));

    /// <inheritdoc/>
    public Task<ProjectionFuturesSnapshot> GetFuturesWithReferencesIfChanged(ProjectionFuturesStamp? known) =>
        Task.FromResult(SnapshotIfChanged(known, State.Futures));

    /// <inheritdoc/>
    public Task<int> AddFuture(ProjectionFuture future) => AddFutureWithEvent(future, pinned: false);

    /// <inheritdoc/>
    public Task<int> AddPinnedFuture(ProjectionFuture future) => AddFutureWithEvent(future, pinned: true);

    /// <inheritdoc/>
    public async Task<int> AddFutureReference(ProjectionFuture future, bool pinned)
    {
        if (!ProjectionFutureReferenceFloor.IsReached(ServiceProvider.GetService<IClusterReleases>()))
        {
            // A membership change between the writer and this grain must not persist a reference below the floor.
            throw new ProjectionFutureReferencesNotSupportedByCluster();
        }

        return await Add(future, pinned);
    }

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
        else
        {
            // It can have been parked while the caller resolved it.
            await RemoveParked(futureId);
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
        CanBeFromSameSequence((left.EventSequenceId, left.IsReference), (right.EventSequenceId, right.IsReference));

    static bool CanBeFromSameSequence((EventSequenceId? Id, bool IsReference) left, (EventSequenceId? Id, bool IsReference) right) =>
        (left.Id is null && !left.IsReference) ||
        (right.Id is null && !right.IsReference) ||
        left.Id == right.Id;

    /// <summary>
    /// Checks whether a held future without a known sequence is for another event than one with the same sequence number and a known
    /// sequence. A sequence number is one event within a sequence, so the held future is then from a sequence the projection has left.
    /// </summary>
    /// <remarks>
    /// The time the event occurred is not compared: a reference does not carry it, and storage can change its precision.
    /// </remarks>
    /// <param name="held">The future that is held.</param>
    /// <param name="incoming">The future to add.</param>
    /// <returns>True when the event type or the event source shows that the events differ; otherwise false.</returns>
    static bool IsFromPreviousSequence(ProjectionFuture held, ProjectionFuture incoming) =>
        held.EventSequenceId is null &&
        !held.IsReference &&
        incoming.EventSequenceId is not null &&
        (held.Event.Context.EventType.Id != incoming.Event.Context.EventType.Id ||
         held.Event.Context.EventSourceId != incoming.Event.Context.EventSourceId);

    async Task<int> AddFutureWithEvent(ProjectionFuture future, bool pinned)
    {
        if (future.IsReference)
        {
            // A caller of these methods can be a silo that would not get the reference back.
            throw new ProjectionFutureReferencesNotSupportedByCluster();
        }

        return await Add(future, pinned);
    }

    async Task<int> Add(ProjectionFuture future, bool pinned)
    {
        EnsureIndexes();
        var isReplay = future.Event.Context.ObservationState.HasFlag(EventObservationState.Replay);
        var parkedDuplicates = isReplay || _parkedCount > 0 || IsDuplicate(future, pinned)
            ? await FindParkedDuplicates(future, pinned)
            : [];
        if (parkedDuplicates.Any(_byId.ContainsKey))
        {
            // A parking write may have succeeded without this activation seeing it.
            await ReconcileFutures();
        }

        var fromPreviousSequence = HeldFromPreviousSequence(future);
        var isPendingDuplicate = IsDuplicate(future, pinned);
        var isParkedDuplicate = !isReplay && parkedDuplicates.Length > 0;
        if (!isPendingDuplicate && !isParkedDuplicate)
        {
            // Saving to a parked id would update that row without making it pending.
            await Store(parkedDuplicates.Contains(future.Id) ? future with { Id = ProjectionFutureId.New() } : future);
        }

        // Leave the parked copies in storage until there is a pending future, and clean them up on retry too.
        if (isReplay || isPendingDuplicate)
        {
            foreach (var id in parkedDuplicates.Where(id => !_byId.ContainsKey(id)))
            {
                await RemoveParked(id);
            }
        }

        // Only after the new future is stored, so that a failure in between leaves both.
        await RemoveFromPreviousSequence(fromPreviousSequence);
        return State.Futures.Count;
    }

    async Task Store(ProjectionFuture future)
    {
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
    }

    async Task RemoveFromPreviousSequence(IEnumerable<ProjectionFuture> futures)
    {
        foreach (var future in futures)
        {
            try
            {
                await ResolveFuture(future.Id);
            }
            catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
            {
                // It no longer hides the new future, and it is removed when the event is deferred again.
                _logger.FailedToRemoveFutureFromPreviousSequence(exception.GetType().Name, future.Id, future.Event.Context.SequenceNumber, future.ProjectionId);
            }
        }
    }

    ProjectionFuture[] HeldFromPreviousSequence(ProjectionFuture future) =>
        _bySequenceNumber.TryGetValue(future.Event.Context.SequenceNumber, out var existing)
            ? existing.Where(held => IsFromPreviousSequence(held, future)).ToArray()
            : [];

    bool IsDuplicate(ProjectionFuture future, bool pinned) =>
        _bySequenceNumber.TryGetValue(future.Event.Context.SequenceNumber, out var existing) &&
        existing.Exists(other =>
            (!pinned || other.Event.Context.EventType == future.Event.Context.EventType) &&
            CanBeFromSameSequence(other, future) &&
            !IsFromPreviousSequence(other, future));

    ProjectionFuture[] FuturesWithoutReferences() => State.Futures.Where(future => !future.IsReference).ToArray();

    ProjectionFuturesSnapshot SnapshotIfChanged(ProjectionFuturesStamp? known, IEnumerable<ProjectionFuture> futures)
    {
        var stamp = new ProjectionFuturesStamp(_activation, _version);
        return new(stamp, stamp == known ? null : futures, futures.Count());
    }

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

        _failedExaminations.IntersectWith(_byId.Keys);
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
        _failedExaminations.Remove(future.Id);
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
