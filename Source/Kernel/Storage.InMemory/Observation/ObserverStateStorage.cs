// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation;

/// <summary>
/// Represents an in-memory implementation of <see cref="IObserverStateStorage"/>.
/// </summary>
public sealed class ObserverStateStorage : IObserverStateStorage, IDisposable
{
    readonly ConcurrentDictionary<ObserverId, VersionedObserverState> _states = new();
    readonly ConcurrentDictionary<ObserverId, DateTimeOffset> _runningStatesChangedAt = new();
    readonly ConcurrentDictionary<ObserverId, DateTimeOffset> _lastSeenAt = new();
    readonly ReplaySubject<IEnumerable<ObserverState>> _allSubject = new(1);

    /// <summary>Serializes every mutation, so a timestamp write cannot interleave with a delete, rename or ownership change.</summary>
    readonly Lock _mutationLock = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ObserverStateStorage"/> class.
    /// </summary>
    public ObserverStateStorage() => _allSubject.OnNext(Snapshot());

    /// <inheritdoc/>
    public ISubject<IEnumerable<ObserverState>> ObserveAll() => _allSubject;

    /// <inheritdoc/>
    public async Task<ObserverState> Get(ObserverId observerId) => (await GetVersioned(observerId)).State;

    /// <inheritdoc/>
    public Task<VersionedObserverState> GetVersioned(ObserverId observerId) =>
        Task.FromResult(_states.TryGetValue(observerId, out var record)
            ? record with { State = CopyPartitionSets(record.State) }
            : new(CopyPartitionSets(ObserverState.Empty), ObserverStateRevision.Absent));

    /// <inheritdoc/>
    public Task<IEnumerable<ObserverState>> GetAll() => Task.FromResult<IEnumerable<ObserverState>>(Snapshot());

    /// <inheritdoc/>
    public Task<IEnumerable<ObserverId>> GetRetired(IEnumerable<ObserverId> observerIds) =>
        Task.FromResult<IEnumerable<ObserverId>>(observerIds.Distinct()
            .Where(id => _states.TryGetValue(id, out var state) && state.State.AlertDisposition == AlertDisposition.Retired)
            .ToArray());

    /// <inheritdoc/>
    public Task<IEnumerable<ObserverId>> GetDisconnected(IEnumerable<ObserverId> observerIds) =>
        Task.FromResult<IEnumerable<ObserverId>>(observerIds.Distinct()
            .Where(id => _states.TryGetValue(id, out var state) && state.State.RunningState == ObserverRunningState.Disconnected)
            .ToArray());

    /// <inheritdoc/>
    public Task<ObserverStateSaveResult> Save(ObserverState state, EventSequenceId owner, ObserverStateRevision expectedRevision)
    {
        var proposed = ObserverStateRevision.New();
        lock (_mutationLock)
        {
            var existing = _states.GetValueOrDefault(state.Identifier) ?? MissingRecord();
            var refusal = ObserverStateSaveResolution.Resolve(existing.State.Owner, existing.Revision, owner, expectedRevision, proposed);
            if (refusal is not null) return Task.FromResult(refusal);

            _states[state.Identifier] = new(PreserveControl(CopyPartitionSets(state), existing.State) with { Owner = owner }, proposed);
        }

        _allSubject.OnNext(Snapshot());
        return Task.FromResult(ObserverStateSaveResult.Saved(proposed));
    }

    /// <inheritdoc/>
    public Task ClaimOwnership(ObserverId observerId, EventSequenceId owner)
    {
        lock (_mutationLock)
        {
            if (!_states.TryGetValue(observerId, out var existing)) return Task.CompletedTask;
            _states[observerId] = existing with { State = existing.State with { Owner = owner } };
        }

        _allSubject.OnNext(Snapshot());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<DateTimeOffset?> GetRunningStateChangedAt(ObserverId observerId) =>
        Task.FromResult<DateTimeOffset?>(_runningStatesChangedAt.TryGetValue(observerId, out var changedAt) ? changedAt : null);

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetRunningStatesChangedAt() =>
        Task.FromResult<IReadOnlyDictionary<ObserverId, DateTimeOffset>>(new Dictionary<ObserverId, DateTimeOffset>(_runningStatesChangedAt));

    /// <inheritdoc/>
    public Task<bool> SaveRunningStateChangedAt(ObserverId observerId, DateTimeOffset? runningStateChangedAt, EventSequenceId owner)
    {
        lock (_mutationLock)
        {
            if (!CanWriteSideField(observerId, owner))
            {
                return Task.FromResult(false);
            }

            if (runningStateChangedAt is null)
            {
                _runningStatesChangedAt.TryRemove(observerId, out _);
            }
            else
            {
                _runningStatesChangedAt[observerId] = runningStateChangedAt.Value;
            }
        }

        _allSubject.OnNext(Snapshot());
        return Task.FromResult(true);
    }

    /// <inheritdoc/>
    public Task<bool> SaveLastSeenAt(ObserverId observerId, DateTimeOffset lastSeenAt, EventSequenceId owner)
    {
        lock (_mutationLock)
        {
            if (!CanWriteSideField(observerId, owner))
            {
                return Task.FromResult(false);
            }

            _lastSeenAt[observerId] = lastSeenAt;
        }

        return Task.FromResult(true);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetLastSeenAt(IEnumerable<ObserverId> observerIds, DateTimeOffset startedAt)
    {
        var result = new Dictionary<ObserverId, DateTimeOffset>();
        lock (_mutationLock)
        {
            foreach (var observerId in observerIds.Distinct().Where(_states.ContainsKey))
            {
                result[observerId] = _lastSeenAt.GetOrAdd(observerId, startedAt);
            }
        }

        return Task.FromResult<IReadOnlyDictionary<ObserverId, DateTimeOffset>>(result);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<ObserverId, ObserverDurableSubscription>> GetDurableSubscriptions(EventSequenceId owner)
    {
        IReadOnlyDictionary<ObserverId, ObserverDurableSubscription> result = _states
            .Where(entry => entry.Value.State.DurableSubscription is not null && entry.Value.State.Owner == owner)
            .ToDictionary(entry => entry.Key, entry => entry.Value.State.DurableSubscription!);
        return Task.FromResult(result);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<ObserverId, EventSequenceNumber>> GetNextEventSequenceNumbers(EventSequenceId owner)
    {
        IReadOnlyDictionary<ObserverId, EventSequenceNumber> result = _states
            .Where(entry => entry.Value.State.DurableSubscription is not null && entry.Value.State.Owner == owner)
            .ToDictionary(entry => entry.Key, entry => entry.Value.State.NextEventSequenceNumber);
        return Task.FromResult(result);
    }

    /// <inheritdoc/>
    public Task Delete(ObserverId observerId)
    {
        lock (_mutationLock)
        {
            if (!_states.TryRemove(observerId, out _)) return Task.CompletedTask;
            _runningStatesChangedAt.TryRemove(observerId, out _);
            _lastSeenAt.TryRemove(observerId, out _);
        }

        _allSubject.OnNext(Snapshot());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Rename(ObserverId currentId, ObserverId newId)
    {
        lock (_mutationLock)
        {
            if (!_states.TryRemove(currentId, out var state)) return Task.CompletedTask;
            _states[newId] = state with { State = state.State with { Identifier = newId } };
            if (_runningStatesChangedAt.TryRemove(currentId, out var changedAt))
            {
                _runningStatesChangedAt[newId] = changedAt;
            }

            if (_lastSeenAt.TryRemove(currentId, out var lastSeenAt))
            {
                _lastSeenAt[newId] = lastSeenAt;
            }
        }

        _allSubject.OnNext(Snapshot());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void Dispose() => _allSubject.Dispose();

    static ObserverState PreserveControl(ObserverState state, ObserverState existing) => state with
    {
        TypeSetControl = state.TypeSetControl is not null &&
            (existing.TypeSetControl is null || state.TypeSetControl.Revision.Value >= existing.TypeSetControl.Revision.Value)
                ? state.TypeSetControl
                : existing.TypeSetControl,
        Initialization = state.Initialization ?? existing.Initialization
    };

    static VersionedObserverState MissingRecord() => new(ObserverState.Empty, ObserverStateRevision.Absent);

    static ObserverState CopyPartitionSets(ObserverState state) => state with
    {
        // Activations mutate these sets in place. Only a successful save may change the stored snapshot.
        CatchingUpPartitions = new HashSet<Key>(state.CatchingUpPartitions),
        ReplayingPartitions = new HashSet<Key>(state.ReplayingPartitions),
        InFlightPartitions = new HashSet<Key>(state.InFlightPartitions),
        PassedByPartitionJobs = state.PassedByPartitionJobs?.ToArray()
    };

    ObserverState[] Snapshot() => _states.Values.Select(record => CopyPartitionSets(record.State)).ToArray();

    bool CanWriteSideField(ObserverId observerId, EventSequenceId owner) =>
        _states.TryGetValue(observerId, out var record) && (record.State.Owner is null || record.State.Owner == owner);
}
