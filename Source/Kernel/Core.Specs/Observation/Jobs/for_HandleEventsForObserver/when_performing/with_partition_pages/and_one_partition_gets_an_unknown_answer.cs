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
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [(Key)"module"] = ObserverSubscriberResult.Ok(3UL),
                [(Key)"feature"] = new(answer, EventSequenceNumber.Unavailable, [], string.Empty)
            }));

        var result = await _jobStep.InvokePerformStep(_performState);

        result.TryGetResult(out var stepResult).ShouldBeTrue();
        (stepResult.TryGetError(out var error) && !error.Cancelled).ShouldBeTrue();
        await _observer.Received(1).PartitionFailed((Key)"feature", (EventSequenceNumber)2UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
        _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(1);
    }
}
