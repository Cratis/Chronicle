// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

public class and_an_older_retry_succeeds_after_a_partition_replay_failed : for_Observer.given.a_partition_replay_of_a_failed_partition
{
    async Task Establish()
    {
        await ReportReplayFailure();
        await _observer.PartitionReplayed(Partition, 2UL, EventSequenceNumber.Unavailable, [], null, _replay);
    }

    async Task Because() => await _observer.FailedPartitionRecovered(Partition, 9UL, 9UL, retryStart: _retry.FromSequenceNumber, recoveryToken: _retry.RecoveryToken);

    [Fact] void should_keep_the_failure_the_replay_recorded() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(3));
}
