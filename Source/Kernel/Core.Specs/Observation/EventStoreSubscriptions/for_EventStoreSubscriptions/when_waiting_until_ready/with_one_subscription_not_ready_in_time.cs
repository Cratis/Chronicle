// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class with_one_subscription_not_ready_in_time : given.an_event_store_subscriptions_service
{
    IEventStoreSubscriptionsManager _subscriptionsManager;
    List<TimeSpan> _timeouts;
    EventStoreSubscriptionsReadiness _result;

    void Establish()
    {
        _timeouts = [];
        _subscriptionsManager = Substitute.For<IEventStoreSubscriptionsManager>();
        _subscriptionsManager
            .WaitUntilSubscribed(Arg.Any<EventStoreSubscriptionId>(), Arg.Do<TimeSpan>(_timeouts.Add))
            .Returns(call => call.Arg<EventStoreSubscriptionId>().Value == "slow" ? throw new TimeoutException() : Task.CompletedTask);
        _grainFactory.GetGrain<IEventStoreSubscriptionsManager>(Arg.Any<string>()).Returns(_subscriptionsManager);
    }

    async Task Because() => _result = await _service.WaitUntilReady(new WaitForEventStoreSubscriptions
    {
        TargetEventStore = "target-event-store",
        SubscriptionIds = ["ready", "slow", "ready"],
        TimeoutMilliseconds = 60_000
    });

    [Fact] void should_report_only_the_subscription_that_was_not_ready() => _result.NotReady.ShouldContainOnly("slow");
    [Fact] void should_wait_once_per_distinct_subscription() => _timeouts.Count.ShouldEqual(2);
    [Fact] void should_cap_the_wait_at_the_configured_readiness_timeout() => _timeouts.ShouldEachConformTo(timeout => timeout <= TimeSpan.FromSeconds(5));
}
