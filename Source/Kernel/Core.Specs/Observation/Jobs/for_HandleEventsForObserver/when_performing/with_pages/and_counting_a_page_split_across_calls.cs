// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_counting_a_page_split_across_calls : given.a_page_job_step
{
    given.ObservationCounter _observations;

    protected override void ConfigureBeforeActivation() => _observations = new(_silo);

    void Establish() => _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
        .Returns(call =>
        {
            var page = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
            _pages.Add(page);
            return ObserverSubscriberResult.Ok(page[0].Context.SequenceNumber);
        });

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    void Destroy() => _observations.Dispose();

    [Fact] void should_use_multiple_calls() => _pages.Count.ShouldEqual(3);
    [Fact] void should_count_the_page_once() => _observations.Total.ShouldEqual(1);
}
