// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The partition failed at event 7, so its retry does not read the discarded event 5. Something else has to deliver it.
/// </summary>
public class and_a_discard_below_its_failed_partitions_retry_is_reported_while_observing : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 7UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);

    [Fact] void should_have_the_partition_failed() => _failedPartitionsStorage.State.IsFailed("Q").ShouldBeTrue();
    [Fact] void should_still_have_the_discarded_event_read() => IsStillRead(5UL).ShouldBeTrue();

    bool IsStillRead(EventSequenceNumber discarded) =>
        _stateStorage.State.NextEventSequenceNumber <= discarded ||
        (_failedPartitionsStorage.State.TryGet("Q", out var failure) && failure.EffectiveRetryStart <= discarded) ||
        _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>().Any(_ => _.FromSequenceNumber <= discarded);
}
