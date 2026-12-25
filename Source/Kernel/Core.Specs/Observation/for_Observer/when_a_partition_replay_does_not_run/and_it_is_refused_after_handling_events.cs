// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_replay_does_not_run;

public class and_it_is_refused_after_handling_events : given.an_observer_with_counts_for_a_partition_whose_replay_does_not_run
{
    void Establish() => ReplayJobStarts(JobId.New());

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        await _observer.ReportHandledEvents(_partition, new Dictionary<EventTypeId, EventCount> { [_replayed.Id] = 1UL }, JobStepId.New(), 3UL);
        await _observer.ReleaseRefusedPartitionReplay(_partition, _heldBack);
    }

    [Fact] void should_only_count_what_the_replay_handled() => _stored.Single().ShouldEqual(new KeyValuePair<EventTypeId, EventCount>(_replayed.Id, 1UL));
    [Fact] void should_not_count_events_twice_in_the_total() => Total.ShouldEqual((EventCount)11UL);
}
