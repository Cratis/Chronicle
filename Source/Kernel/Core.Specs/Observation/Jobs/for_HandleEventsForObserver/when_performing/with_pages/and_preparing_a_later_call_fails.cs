// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_preparing_a_later_call_fails : given.a_page_job_step
{
    int _preparations;

    void Establish()
    {
        _eventCursor.Current.Returns(Enumerable.Range(1, 6).Select(number => CreateEvent((ulong)number, "module")).ToArray());
        _eventCompliance.Configure().Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(call => ++_preparations == 2
                ? Task.FromException<AppendedEvent[]>(new InvalidOperationException("page preparation failed"))
                : Task.FromResult(call.Arg<IEnumerable<AppendedEvent>>().ToArray()));
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var page = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _pages.Add(page);
                return ObserverSubscriberResult.Ok(page[1].Context.SequenceNumber);
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_not_dispatch_another_page() => _pages.Count.ShouldEqual(1);
    [Fact] void should_send_only_the_unacknowledged_events_to_the_partition() => _handledBatches.SelectMany(batch => batch.SequenceNumbers).Select(number => number.Value).ShouldEqual(new ulong[] { 3, 4, 5, 6 });
    [Fact] void should_checkpoint_the_last_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)6UL);
}
