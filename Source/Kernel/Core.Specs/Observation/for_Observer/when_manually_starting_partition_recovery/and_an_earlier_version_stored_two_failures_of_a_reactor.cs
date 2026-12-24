// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_an_earlier_version_stored_two_failures_of_a_reactor : given.failures_from_an_earlier_version
{
    void Establish() => GivenObserver(ObserverType.Reactor);

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_start_from_the_first_failure() => _started.FromSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_not_warn() => _warnings.ShouldBeEmpty();
}
