// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_a_partition_with_pending_counts;

public class and_the_replay_does_not_run : given.an_observer_with_pending_counts_for_a_partition
{
    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_keep_the_reported_events() => _stored[_replayed.Id].ShouldEqual((EventCount)4UL);
    [Fact] void should_keep_the_live_event() => _stored[event_type.Id].ShouldEqual((EventCount)1UL);
    [Fact] void should_keep_every_event_in_the_total() => Total.ShouldEqual((EventCount)18UL);
}
