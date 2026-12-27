// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_a_late_replay_in_its_place_defers_without_its_claim : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    readonly ManualTimeProvider _clock = new();

    public and_a_late_replay_in_its_place_defers_without_its_claim() => _timeProvider = _clock;

    void Establish() => _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
        .Returns(Task.FromException<Result<JobId, StartJobError>>(new TimeoutException()));

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        _clock.Advance(TimeSpan.FromMinutes(5));
        await _observer.RunWatchdogAsync();

        var job = JobId.New();
        var now = DateTimeOffset.UtcNow;
        await _observer.PartitionDeferred(
            _waitingPartition,
            new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddHours(1), EventSequenceNumber.First),
            null,
            null,
            new PartitionFailureContext(ReplayEpoch: new ReplayEpoch(job.Value)) { ReplayJobId = job });

        _clock.Advance(TimeSpan.FromMinutes(5));
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_not_hold_the_partition_for_ever() => Stored.ReplayingPartitions.ShouldNotContain(_waitingPartition);
    [Fact] void should_not_defer_the_partition() => Failed.Single().Deferral.ShouldBeNull();
    [Fact] void should_fail_the_partition_from_the_first_event() => Failed.Single().EffectiveRetryStart.ShouldEqual(EventSequenceNumber.First);
}
