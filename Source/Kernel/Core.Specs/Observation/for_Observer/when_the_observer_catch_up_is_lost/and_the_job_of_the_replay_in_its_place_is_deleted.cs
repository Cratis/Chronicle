// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Diagnostics.Load;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_job_of_the_replay_in_its_place_is_deleted : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    readonly ManualTimeProvider _clock = new();

    bool _heldWhenTheJobIsFoundMissing;
    bool _failedWhenTheJobIsFoundMissing;

    public and_the_job_of_the_replay_in_its_place_is_deleted() => _timeProvider = _clock;

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        _jobs.Clear();
        await _observer.RunWatchdogAsync();
        _heldWhenTheJobIsFoundMissing = Stored.ReplayingPartitions.Contains(_waitingPartition);
        _failedWhenTheJobIsFoundMissing = Failed.Any();
        _clock.Advance(TimeSpan.FromMinutes(5));
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_hold_the_partition_at_first() => _heldWhenTheJobIsFoundMissing.ShouldBeTrue();
    [Fact] void should_not_fail_the_partition_at_first() => _failedWhenTheJobIsFoundMissing.ShouldBeFalse();
    [Fact] void should_not_hold_the_partition() => Stored.ReplayingPartitions.ShouldNotContain(_waitingPartition);
    [Fact] void should_fail_the_partition_from_the_first_event() => Failed.Single().EffectiveRetryStart.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_rebuild_the_read_model_when_it_is_retried() => Failed.Single().ReplayEpoch.ShouldNotBeNull();
}
