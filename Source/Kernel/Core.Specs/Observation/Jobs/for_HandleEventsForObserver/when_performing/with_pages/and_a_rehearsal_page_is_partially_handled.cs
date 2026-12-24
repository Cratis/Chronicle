// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_a_rehearsal_page_is_partially_handled : given.a_page_job_step
{
    readonly List<ulong> _handled = [];
    readonly List<HandledEventsReport> _reports = [];

    void Establish()
    {
        _eventCursor.Current.Returns([MirrorAt(1), CreateEvent(2UL, "module"), MirrorAt(3), CreateEvent(4UL, "module"), MirrorAt(5)]);
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var sequenceNumber = call.Arg<IEnumerable<AppendedEvent>>().First().Context.SequenceNumber;
                _handled.Add(sequenceNumber.Value);
                return ObserverSubscriberResult.Ok(sequenceNumber);
            });
        _observer.ReportHandledEventsBatch(Arg.Any<JobStepId>(), Arg.Do<IReadOnlyList<HandledEventsReport>>(_reports.AddRange))
            .Returns(Task.CompletedTask);
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_handle_each_visible_event_once() => _handled.ShouldEqual(new ulong[] { 2, 4 });
    [Fact] void should_never_deliver_production_copies() => _pageSubscriber.DidNotReceive().OnNextPage(
        Arg.Is<IEnumerable<AppendedEvent>>(events => events.Any(@event => BranchProvenance.IsMirrored(@event.Context.Causation))),
        Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_account_for_each_event_once() => _reports.SelectMany(report => report.Counts.Values).Aggregate(EventCount.Zero, (total, count) => total + count).ShouldEqual((EventCount)5UL);
    [Fact] void should_checkpoint_past_the_trailing_production_copy() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)5UL);

    static AppendedEvent MirrorAt(ulong number)
    {
        var @event = CreateEvent(number, "module");
        return @event with { Context = @event.Context with { Causation = [BranchProvenance.ForMirror(number, DateTimeOffset.UnixEpoch)] } };
    }
}
