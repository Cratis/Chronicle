// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// The replay leaves every later event of the partition to the recovery, so the bound of the earlier partition replay must not end it.
/// </summary>
public class when_a_replay_fails_a_partition_that_a_bounded_partition_replay_failed : given.an_observer_with_subscription
{
    async Task Establish() => await Fail(4UL, new PartitionFailureContext(ReplayEpoch: new ReplayEpoch(Guid.NewGuid()), ReplayUpTo: 5UL));

    async Task Because() => await Fail(3UL, new PartitionFailureContext { ReplayJobId = JobId.New() });

    Task Fail(ulong failedAt, PartitionFailureContext context) =>
        _observer.PartitionFailed("partition", failedAt, ["failed"], string.Empty, FailureKind.Handling, null, null, context);

    [Fact] void should_recover_without_a_bound() => _failedPartitionsState.Partitions.Single().ReplayUpTo.ShouldBeNull();
}
