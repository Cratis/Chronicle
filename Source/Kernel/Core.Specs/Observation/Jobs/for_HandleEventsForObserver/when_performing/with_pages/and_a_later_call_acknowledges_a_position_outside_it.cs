// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_a_later_call_acknowledges_a_position_outside_it : given.a_page_job_step
{
    Catch<JobStepResult> _result;

    void Establish() => _eventCursor.Current.Returns(Enumerable.Range(1, 6).Select(number => CreateEvent((ulong)number, "module")).ToArray());

    [Theory]
    [InlineData(1UL)]
    [InlineData(7UL)]
    public async Task should_fail_without_moving_the_checkpoint(ulong position)
    {
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                _pages.Add(call.Arg<IEnumerable<AppendedEvent>>().ToArray());
                return ObserverSubscriberResult.Ok(_pages.Count == 1 ? 2UL : position);
            });

        _result = await _jobStep.InvokePerformStep(_performState);

        _pages.Count.ShouldEqual(2);
        _result.Match(result => result.TryGetError(out _), _ => false).ShouldBeTrue();
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
    }
}
