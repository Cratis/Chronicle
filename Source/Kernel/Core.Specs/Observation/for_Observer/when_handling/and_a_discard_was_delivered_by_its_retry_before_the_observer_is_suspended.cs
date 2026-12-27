// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The retry from event 3 started after the discard of event 5 was reported and handled everything through event 9.
/// </summary>
public class and_a_discard_was_delivered_by_its_retry_before_the_observer_is_suspended : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 3UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        EventSequenceDoesNotHaveNextEvent(10UL);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
        await _observer.TryStartRecoverJobForFailedPartition("Q");
        var retry = _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
        await _observer.FailedPartitionRecovered("Q", 9UL, 9UL, retryStart: retry.FromSequenceNumber, recoveryToken: retry.RecoveryToken);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Suspended };
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([]);

    [Fact] void should_have_cleared_the_failure() => _failedPartitionsStorage.State.IsFailed("Q").ShouldBeFalse();
    [Fact] void should_leave_the_persisted_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
}
