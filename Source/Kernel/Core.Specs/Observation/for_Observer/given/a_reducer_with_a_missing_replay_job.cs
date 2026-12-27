// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_reducer_with_a_missing_replay_job : an_observer_with_an_ownerless_partition_replay
{
    protected static readonly TimeSpan _wait = TimeSpan.FromMinutes(5);
    protected readonly ReplayWaitClock _clock = new();

    public a_reducer_with_a_missing_replay_job() => _timeProvider = _clock;

    protected PartitionClaim Claim => _stateStorage.State.PartitionClaims!.Single();

    protected bool IsHeld => _stateStorage.State.ReplayingPartitions.Contains(_partition);

    void Establish() => _sink.SupportsIsolatedReplace.Returns(true);

    protected async Task AdvanceAndCheck(TimeSpan by)
    {
        _clock.Advance(by);
        await _observer.RunWatchdogAsync();
    }

    protected Task<bool> LateJobMayRun()
    {
        var request = ReplayRequest();
        return new ObserverOwnershipEpochRule().MayRun(new(new(JobKey.NotSet, JobId.New(), JobType.NotSet, request), request, _storage), CancellationToken.None);
    }

    protected void ChangeStoredEnd(DateTimeOffset? end) =>
        _stateStorage.State = _stateStorage.State with { PartitionClaims = [Claim with { WaitsUntil = end }] };

    protected async Task RestartAndRoute()
    {
        await Crash();
        _observer.SetSubscription(subscription);
        await RouteAndRepair();
    }

    protected class ReplayWaitClock : ManualTimeProvider
    {
        static readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _start + GetElapsedTime(0);
    }
}
