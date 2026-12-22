// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Observer state storage that keeps what was persisted apart from what is in memory, as a real provider does, and
/// can fail the next write of a given running state or the next write that clears a webhook retirement.
/// </summary>
public class snapshotting_observer_state_storage : IStorage<ObserverState>, IStorageStats
{
    ObserverRunningState? _failNextWriteOf;
    Exception? _writeFailure;
    Exception? _clearingFailure;
    bool _commitClearingBeforeFailing;
    bool _loseWritesAfterClearing;
    bool _losesWrites;

    public ObserverState State { get; set; } = new();
    public ObserverState PersistedState { get; set; } = new();
    public TestStorageStats Stats { get; } = new() { Reads = -1 };
    public string Etag => string.Empty;
    public bool RecordExists { get; private set; }
    public bool ClearingFailureReached { get; private set; }

    public void FailNextWriteOf(ObserverRunningState runningState, Exception failure)
    {
        _failNextWriteOf = runningState;
        _writeFailure = failure;
    }

    public void FailNextClearingOfWebhookRetirement(Exception failure, bool afterCommit)
    {
        _clearingFailure = failure;
        _commitClearingBeforeFailing = afterCommit;
    }

    /// <summary>
    /// Loses every write after the one that clears the webhook retirement, as when the silo dies right after it.
    /// </summary>
    public void LoseWritesAfterClearingOfWebhookRetirement() => _loseWritesAfterClearing = true;

    public void AcceptWrites() => _loseWritesAfterClearing = _losesWrites = false;

    public Task ReadStateAsync()
    {
        Stats.Reads++;
        State = Snapshot(PersistedState);
        return Task.CompletedTask;
    }

    public Task WriteStateAsync()
    {
        if (_losesWrites) return Task.CompletedTask;
        _losesWrites = _loseWritesAfterClearing && PersistedState.WebhookRetirement is not null && State.WebhookRetirement is null;

        if (_failNextWriteOf is { } runningState && State.RunningState == runningState)
        {
            _failNextWriteOf = null;
            return Task.FromException(_writeFailure!);
        }

        if (_clearingFailure is { } clearingFailure && PersistedState.WebhookRetirement is not null && State.WebhookRetirement is null)
        {
            _clearingFailure = null;
            ClearingFailureReached = true;
            if (_commitClearingBeforeFailing) Commit();
            return Task.FromException(clearingFailure);
        }

        Commit();
        return Task.CompletedTask;
    }

    public Task ClearStateAsync()
    {
        State = new();
        PersistedState = new();
        RecordExists = false;
        Stats.Clears++;
        return Task.CompletedTask;
    }

    void Commit()
    {
        PersistedState = Snapshot(State);
        RecordExists = true;
        Stats.Writes++;
    }

    static ObserverState Snapshot(ObserverState state) => state with
    {
        ReplayingPartitions = state.ReplayingPartitions.ToHashSet(),
        CatchingUpPartitions = state.CatchingUpPartitions.ToHashSet(),
        InFlightPartitions = state.InFlightPartitions.ToHashSet()
    };
}
