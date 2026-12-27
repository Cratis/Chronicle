// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_other_partitions_restart_after_failed_writes : given.a_page_step_with_a_marked_window
{
    async Task Establish()
    {
        ArrangeMarkedWindow(checkpoint: 5UL, namesWrite: true, acknowledged: 7UL);
        _performState.SkipFailedPartitions = true;
        var failedKeys = new List<Key>();
        _observer.GetFailedPartitionKeys().Returns(_ => Task.FromResult<IEnumerable<Key>>(failedKeys));
        _observer.When(observer => observer.PartitionFailed((Key)"A", (EventSequenceNumber)6UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling))
            .Do(_ => failedKeys.Add((Key)"A"));
        await _jobStep.InvokePerformStep(_performState);

        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromResult(Windows()));
        _eventCursor.MoveNext().Returns(true, false);
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => ObserverSubscriberResult.Ok(call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber));
        _pageSubscriber.ClearReceivedCalls();
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    [Fact] void should_restart_at_the_unchanged_checkpoint() => _startSequenceNumber.ShouldEqual((EventSequenceNumber)6UL);

    [Fact] async Task should_deliver_only_the_other_partition() =>
        await _pageSubscriber.Received(1).OnNextPage(
            Arg.Is<IEnumerable<AppendedEvent>>(events => events.Select(e => e.Context.SequenceNumber.Value).SequenceEqual(new ulong[] { 6 })),
            Arg.Any<ObserverSubscriberContext>());
}
