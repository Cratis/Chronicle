// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

/// <summary>
/// A failure and a retry stored by an earlier version have no token. The retry skipped the first failed event.
/// </summary>
public class and_a_retry_without_a_token_started_after_the_first_failure : given.all_dependencies
{
    void Establish()
    {
        var failure = _failedPartitionsStorage.State.Partitions.Single();
        failure.Attempts = [new() { SequenceNumber = 42UL }, new() { SequenceNumber = 44UL }];
        failure.RetryStart = null;
    }

    async Task Because() => await _observer.FailedPartitionRecovered(_partition, 44UL, 44UL, retryStart: 44UL);

    [Fact] void should_keep_the_failure() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(42));
    [Fact] void should_not_start_catch_up() => CheckDidNotStartCatchupJob();
}
