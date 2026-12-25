// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_an_earlier_version_stored_two_failures_of_a_projection : given.failures_from_an_earlier_version
{
    void Establish() => GivenObserver(ObserverType.Projection);

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_not_deliver_the_events_before_the_last_failure_again() => _started.FromSequenceNumber.ShouldEqual((EventSequenceNumber)50UL);
    [Fact] void should_warn_once_for_the_partition() => _warnings.Count().ShouldEqual(1);
    [Fact] void should_name_the_observer_in_the_warning() => _warnings.Single().ShouldContain(_observerId.Value);
    [Fact] void should_advise_to_replay_the_whole_observer() => _warnings.Single().ShouldContain("whole observer");
}
