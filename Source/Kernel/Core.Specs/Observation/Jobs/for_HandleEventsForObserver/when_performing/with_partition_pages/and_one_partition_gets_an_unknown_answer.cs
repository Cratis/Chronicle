// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

[PerFactSpecificationLifecycle]
public class and_one_partition_gets_an_unknown_answer : given.a_partition_page_job_step
{
    [Theory]
    [InlineData(ObserverSubscriberState.None)]
    [InlineData((ObserverSubscriberState)99)]
    [InlineData(ObserverSubscriberState.Deferred)]
    public async Task should_fail_only_that_partition(ObserverSubscriberState answer)
    {
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns(
            [CreateEvent(1UL, "module"), CreateEvent(2UL, "feature"), CreateEvent(3UL, "module")],
            [CreateEvent(4UL, "feature"), CreateEvent(5UL, "module")]);
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var batches = call.Arg<IReadOnlyList<ObserverPartitionBatch>>();
                _pages.Add(batches);
                return new ObserverPageResult(batches.ToDictionary(_ => _.Partition, _ => _.Partition == (Key)"feature"
                    ? new ObserverSubscriberResult(answer, EventSequenceNumber.Unavailable, [], string.Empty)
                    : ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber)));
            });

        var result = await _jobStep.InvokePerformStep(_performState);

        result.TryGetResult(out var stepResult).ShouldBeTrue();
        (stepResult.TryGetError(out var error) && !error.Cancelled).ShouldBeTrue();
        await _observer.Received(1).PartitionFailed((Key)"feature", (EventSequenceNumber)2UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
        _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(1);
        _pages[1].Select(_ => _.Partition).ShouldContainOnly((Key)"module");
    }
}
