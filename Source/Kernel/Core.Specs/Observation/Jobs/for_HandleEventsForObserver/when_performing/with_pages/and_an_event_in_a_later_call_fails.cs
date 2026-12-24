// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_an_event_in_a_later_call_fails : given.a_page_job_step
{
    void Establish()
    {
        _eventCursor.Current.Returns(Enumerable.Range(1, 6).Select(number => CreateEvent((ulong)number, "module")).ToArray());
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var page = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _pages.Add(page);
                return _pages.Count == 1
                    ? ObserverSubscriberResult.Ok(page[1].Context.SequenceNumber)
                    : ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "boom") with { FailedPartition = (Key)"module", FailedAt = page[0].Context.SequenceNumber };
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_stop_at_the_call_that_failed() => _pages.Select(page => page[0].Context.SequenceNumber.Value).ShouldEqual(new ulong[] { 1, 3 });
    [Fact] void should_checkpoint_only_the_acknowledged_events() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_report_exactly_one_partition_failure() => _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(1);
    [Fact] void should_attribute_the_failure_to_the_failed_event() => _observer.Received(1).PartitionFailed((Key)"module", (EventSequenceNumber)3UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
    [Fact] void should_not_fall_back_to_partition_calls() => _handledBatches.ShouldBeEmpty();
}
