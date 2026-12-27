// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_the_retry_token_write_is_refused_for_a_definition_that_moved_back : for_Observer.given.a_legacy_failure_with_a_retry_token_write_to_reject
{
    Exception? _error;

    void Establish() => RejectFirstWrite(() => new ObserverKeyDoesNotMatchDefinition(_observerKey, (EventSequenceId)"another-sequence"));

    async Task Because() => _error = await Catch.Exception(() => _observer.TryStartRecoverJobForFailedPartition(Partition));

    [Fact] void should_report_that_the_recovery_could_not_start() => _error.ShouldBeOfExactType<FailedPartitionRecoveryCouldNotStart>();
    [Fact] void should_have_reached_the_refused_write() => _writeThrew.ShouldBeTrue();
    [Fact] void should_not_start_a_retry_with_a_token_that_was_not_stored() => _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
}
