// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using NSubstitute.Extensions;
using ReadModelsConfiguration = Cratis.Chronicle.Configuration.ReadModels;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_a_page_is_partially_handled : given.a_page_job_step
{
    protected override ReadModelsConfiguration CreateReadModelsConfig() => new() { MaxBatchSize = 8 };

    void Establish()
    {
        _eventCursor.Current.Returns(Enumerable.Range(1, 16).Select(number => CreateEvent((ulong)number, "module")).ToArray());
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var page = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _pages.Add(page);
                return ObserverSubscriberResult.Ok(_pages.Count == 1 ? page[1].Context.SequenceNumber : page[^1].Context.SequenceNumber);
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_shrink_then_grow_up_to_the_configured_limit() => _pages.Select(page => page.Length).ShouldEqual(new[] { 8, 2, 4, 8 });
    [Fact] void should_resume_at_the_first_unhandled_event() => _pages.Select(page => page[0].Context.SequenceNumber.Value).ShouldEqual(new ulong[] { 1, 3, 5, 9 });
}
