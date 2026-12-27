// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_the_definition_moves_while_storing_the_retry_token : for_Observer.given.a_legacy_failure_with_a_retry_token_write_to_reject
{
    Exception? _callFailure;

    void Establish() => RejectFirstWrite(() =>
    {
        var newSequence = (EventSequenceId)"another-sequence";
        _definitionStorage.State = _definitionStorage.State with { EventSequenceId = newSequence };
        return new ObserverKeyDoesNotMatchDefinition(_observerKey, newSequence);
    });

    async Task Because() => _callFailure = await Catch.Exception(() =>
        _observer.TryStartRecoverJobForFailedPartition(Partition).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] void should_have_reached_the_refused_write() => _writeThrew.ShouldBeTrue();
    [Fact] void should_not_start_a_retry_under_the_old_key() => _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
}
