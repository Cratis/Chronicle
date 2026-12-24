// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_every_event_is_slow : given.a_page_job_step
{
    const int SubscriberTimeoutSeconds = 5;

    readonly given.AdjustableTimeProvider _clock = new();
    readonly ulong[] _sequenceNumbers = Enumerable.Range(1, 41).Select(number => (ulong)number).ToArray();
    readonly List<ulong> _handledEvents = [];
    Catch<JobStepResult> _result;

    protected override TimeProvider CreateTimeProvider() => _clock;

    void Establish()
    {
        _observersConfig = new() { SubscriberTimeout = SubscriberTimeoutSeconds };
        _eventCursor.Current.Returns(_sequenceNumbers.Select(number => CreateEvent(number, "module")).ToArray());
        var timeout = TimeSpan.FromSeconds(SubscriberTimeoutSeconds);

        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var page = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _pages.Add(page);
                var budget = call.Arg<ObserverSubscriberContext>().HandlingBudget;
                var started = _clock.GetUtcNow();
                var lastHandled = EventSequenceNumber.Unavailable;
                foreach (var @event in page)
                {
                    _clock.Advance(TimeSpan.FromMilliseconds(600));
                    if (_clock.GetUtcNow() - started >= timeout)
                    {
                        return Task.FromException<ObserverSubscriberResult>(new TimeoutException());
                    }

                    // Keep completed work even if the call later times out without acknowledging it.
                    lastHandled = @event.Context.SequenceNumber;
                    _handledEvents.Add(lastHandled.Value);
                    if (budget is { } duration && _clock.GetUtcNow() - started >= duration)
                    {
                        break;
                    }
                }

                return Task.FromResult(ObserverSubscriberResult.Ok(lastHandled));
            });
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_use_multiple_page_calls() => _pages.Count.ShouldBeGreaterThan(1);
    [Fact] void should_handle_every_event_once_in_order() => _handledEvents.ToArray().ShouldEqual(_sequenceNumbers);
    [Fact] void should_checkpoint_the_last_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)_sequenceNumbers[^1]);
    [Fact] void should_complete_the_step() => _result.Match(result => result.TryGetError(out _), _ => true).ShouldBeFalse();
}
