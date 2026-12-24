// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events;

public class and_the_observer_cannot_answer_during_the_delivery : given.a_subscriber_with_an_open_bulk_window
{
    static readonly Key _otherPartition = (Key)"the-other-partition";
    readonly TaskCompletionSource _observerIsFree = new();
    bool _completedWhileTheObserverWasBusy;

    void Establish()
    {
        _queued.Add((_otherPartition, 7UL));
        _failuresWhenDrained.Add(new SinkFailedPartition(_otherPartition, 7UL) { Reason = "write rejected" });
        _observer.PartitionFailed(default!, default!, default!, default!, default).ReturnsForAnyArgs(_observerIsFree.Task);
    }

    async Task Because()
    {
        var delivery = Deliver(ObservationOrigin.Live, 10UL);

        // The bound only keeps a delivery that waits for the observer from hanging the run.
        _completedWhileTheObserverWasBusy = await Catch.Exception(async () => await delivery.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System)) is null;
        _observerIsFree.SetResult();
        _result = await delivery;
    }

    [Fact] void should_complete_without_waiting_for_the_observer() => _completedWhileTheObserverWasBusy.ShouldBeTrue();
    [Fact] void should_report_the_delivery_as_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] async Task should_report_the_other_partition() => await _observer.Received(1).PartitionFailed(_otherPartition, 7UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);
}
