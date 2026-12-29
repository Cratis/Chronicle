// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_a_reducer_that_failed_in_an_earlier_version_failed_again_without_a_retry : given.failures_from_an_earlier_version
{
    void Establish() => GivenObserver(ObserverType.Reducer);

    async Task Because()
    {
        await _observer.PartitionFailed(Partition, 60UL, ["later"], string.Empty);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_start_from_the_last_failure_of_the_earlier_version() => _started.FromSequenceNumber.ShouldEqual((EventSequenceNumber)50UL);
}
