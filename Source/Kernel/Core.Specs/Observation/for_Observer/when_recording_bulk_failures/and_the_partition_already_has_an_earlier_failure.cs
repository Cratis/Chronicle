// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_recording_bulk_failures;

public class and_the_partition_already_has_an_earlier_failure : given.an_observer
{
    Task Establish() => _observer.PartitionsFailed([new("partition", 8UL)]);

    Task Because() => _observer.PartitionsFailed([new("partition", 13UL), new("partition", 10UL)]);

    [Fact] void should_keep_the_earliest_retry_position() => _failedPartitionsState.Partitions.Single().EffectiveRetryStart.Value.ShouldEqual(8UL);
}
