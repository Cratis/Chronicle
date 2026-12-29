// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_a_later_call_times_out : given.a_page_job_step
{
    Catch<JobStepResult> _result;

    void Establish()
    {
        _eventCursor.Current.Returns(Enumerable.Range(1, 6).Select(number => CreateEvent((ulong)number, "module")).ToArray());
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var page = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _pages.Add(page);
                return _pages.Count == 1
                    ? Task.FromResult(ObserverSubscriberResult.Ok(page[1].Context.SequenceNumber))
                    : Task.FromException<ObserverSubscriberResult>(new TimeoutException());
            });
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_stop_at_the_call_that_timed_out() => _pages.Select(page => page[0].Context.SequenceNumber.Value).ShouldEqual(new ulong[] { 1, 3 });
    [Fact] void should_checkpoint_only_the_acknowledged_events() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_report_the_acknowledged_events_once() => _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.ReportHandledEventsBatch)).ShouldEqual(1);
    [Fact] void should_not_resend_any_run() => _handledBatches.ShouldBeEmpty();
    [Fact] void should_fail_at_the_first_unacknowledged_event()
    {
        _result.TryGetResult(out var stepResult).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(stepResult, new System.Text.Json.JsonSerializerOptions(), out var failure).ShouldBeTrue();
        failure.Partition.ShouldEqual((Key)"module");
        failure.FailedAt.ShouldEqual((EventSequenceNumber)3UL);
    }
}
