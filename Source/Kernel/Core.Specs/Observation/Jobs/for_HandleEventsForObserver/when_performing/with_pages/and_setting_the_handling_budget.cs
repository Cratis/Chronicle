// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

[PerFactSpecificationLifecycle]
public class and_setting_the_handling_budget : given.a_page_job_step
{
    [Theory]
    [InlineData(5, 2500)]
    [InlineData(0, null)]
    public async Task should_send_half_the_timeout_as_a_budget_when_it_is_enabled(int timeoutSeconds, int? budgetMilliseconds)
    {
        _observersConfig = new() { SubscriberTimeout = timeoutSeconds };
        TimeSpan? budget = budgetMilliseconds is { } milliseconds ? TimeSpan.FromMilliseconds(milliseconds) : null;

        await _jobStep.InvokePerformStep(_performState);

        await _pageSubscriber.Received(1).OnNextPage(
            Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Is<ObserverSubscriberContext>(context => context.HandlingBudget == budget));
    }
}
