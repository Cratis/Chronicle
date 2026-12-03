// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

public class and_the_subscriber_times_out : given.an_observer_with_a_page_subscriber
{
    const string PartitionMarker = "page-partition-marker";
    const string EventSourceMarker = "page-event-source-marker";
    readonly TaskCompletionSource<ObserverPageResult> _unanswered = new();

    protected override Observers CreateObserversConfig() => new() { SubscriberTimeout = 1, WriteCoalescingInterval = 0 };

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer };
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_unanswered.Task);
    }

    async Task Because()
    {
        var @event = EventAt(10UL);
        await _observer.HandlePage(
        [
            new(PartitionMarker, [@event with { Context = @event.Context with { EventSourceId = EventSourceMarker } }]),
            new("other-partition", [EventAt(11UL)])
        ]);
    }

    void Destroy() => _unanswered.TrySetCanceled();

    [Fact] void should_deliver_the_partitions_as_one_page() =>
        _ = _pageSubscriber.Received(1).OnNextPartitions(Arg.Is<IReadOnlyList<ObserverPartitionBatch>>(batches => batches.Count == 2), Arg.Any<ObserverSubscriberContext>());

    [Fact] void should_record_the_partition_timeout_with_separate_observer_identity()
    {
        _failedPartitionsState.Partitions.Count().ShouldEqual(2);
        foreach (var partition in _failedPartitionsState.Partitions) ShouldRecordSubject(partition.LastAttempt);
    }

    void ShouldRecordSubject(FailedPartitionAttempt attempt)
    {
        attempt.Kind.ShouldEqual(FailureKind.Timeout);
        var messages = attempt.Messages.ToArray();
        messages.Length.ShouldEqual(2);
        messages[0].ShouldEqual(new SubscriberCallTimedOut(ObserverSubscriberKey.AllPartitions, TimeSpan.FromSeconds(1)).Message);
        var key = _observerKey;
        foreach (var identifier in new[] { key.ObserverId.Value, nameof(ObserverType.Reducer), key.EventStore.Value, key.Namespace.Value }) messages[1].ShouldContain(identifier);
        Assert.DoesNotContain(PartitionMarker, messages[1]);
        Assert.DoesNotContain(EventSourceMarker, messages[1]);
    }
}
