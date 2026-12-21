// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_waiting_until_subscribed;

public class when_redefined_during_the_observer_check : given.a_manager_with_pinned_generations
{
    Exception _error;

    void Establish()
    {
        var readyChecks = 0;
        _observer.IsSubscriptionEstablished().Returns(_ =>
        {
            // The first check belongs to reconciliation; change the committed policy during readiness itself.
            if (++readyChecks == 2)
            {
                _history.Commit(_definition with { EventTypes = [new EventType("customer", 4)] });
            }

            return true;
        });
    }

    async Task Because() => _error = await Catch.Exception(() => _manager.WaitUntilSubscribed(_definition.Identifier, TimeSpan.Zero));

    [Fact] void should_not_report_the_stale_installation_ready() => _error.ShouldBeOfExactType<TimeoutException>();
}
