// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_a_collapsing_page_has_to_checkpoint_failed_writes : given.a_failed_page_starting_at_the_marked_window
{
    void Establish()
    {
        _observer.GetSubscription().Returns(new ObserverSubscription(
            "observer-id", _performState.ObserverKey, [], typeof(ICollapsingProjectionObserverSubscriber), SiloAddress.Zero));
        var subscriber = Substitute.For<ICollapsingProjectionObserverSubscriber>();
        subscriber.OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(7UL, "Bulk write failed") with { FailedPartition = (Key)"A", FailedAt = 8UL });
        _silo.AddProbe<ICollapsingProjectionObserverSubscriber>(_ => subscriber);
    }

    async Task Because() => _outcome = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_one_failure() => _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(1);

    [Fact] async Task should_record_the_named_partition_at_the_start_of_the_step() =>
        await _observer.Received(1).PartitionFailed((Key)"A", (EventSequenceNumber)6UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);

    [Fact] void should_leave_the_checkpoint_alone() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_keep_the_original_confirmation_error() => FailedWithTheMarkedWindow().ShouldBeTrue();
}
