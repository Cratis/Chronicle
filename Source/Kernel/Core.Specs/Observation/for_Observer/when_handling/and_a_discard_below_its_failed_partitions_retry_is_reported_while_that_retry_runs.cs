// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The retry started at event 7 before the discard of event 5 was reported, so its success does not cover event 5.
/// </summary>
public class and_a_discard_below_its_failed_partitions_retry_is_reported_while_that_retry_runs : given.an_observer_with_skip_detection
{
    RetryFailedPartitionRequest _running;

    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 7UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        await _observer.TryStartRecoverJobForFailedPartition("Q");
        _running = Retries().Single();
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
        await _observer.FailedPartitionRecovered("Q", 9UL, 9UL, retryStart: _running.FromSequenceNumber, recoveryToken: _running.RecoveryToken);
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because() => await _observer.TryStartRecoverJobForFailedPartition("Q");

    [Fact] void should_have_started_the_first_retry_after_the_event() => _running.FromSequenceNumber.ShouldEqual((EventSequenceNumber)7UL);
    [Fact] void should_retry_again_from_the_discarded_event() => Retries().Single().FromSequenceNumber.ShouldEqual((EventSequenceNumber)5UL);

    IEnumerable<RetryFailedPartitionRequest> Retries() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<RetryFailedPartitionRequest>();
}
