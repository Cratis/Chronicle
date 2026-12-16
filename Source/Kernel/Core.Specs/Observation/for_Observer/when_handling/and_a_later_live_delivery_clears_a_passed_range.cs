// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_a_later_live_delivery_clears_a_passed_range : given.an_observer_with_skip_detection
{
    IEnumerable<PassedPartitionJobRange>? _rangesBeforeDelivery;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 102UL };
        await _observer.PartitionFailed("P", 100UL, ["Failed handler"], string.Empty);
        await _observer.FailedPartitionRecovered("P", 103UL);
        _rangesBeforeDelivery = _stateStorage.State.PassedByPartitionJobs;
        _jobsManager.ClearReceivedCalls();
        _subscriber.OnNext((Key)"Q", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(104UL));
    }

    async Task Because() =>
        await _observer.Handle("Q", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 104UL)]);

    [Fact] void should_have_persisted_the_range_passed_by_recovery() => _rangesBeforeDelivery!.ShouldContainOnly(new PassedPartitionJobRange("P", 102UL, 104UL));
    [Fact] void should_clear_the_persisted_range() => _stateStorage.State.PassedByPartitionJobs.ShouldBeNull();
    [Fact] void should_advance_live_progress() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)104UL);
    [Fact]
    void should_not_start_a_repair() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
