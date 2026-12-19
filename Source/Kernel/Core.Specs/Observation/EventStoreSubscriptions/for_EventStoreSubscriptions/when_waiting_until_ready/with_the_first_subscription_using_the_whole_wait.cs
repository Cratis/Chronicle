// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class with_the_first_subscription_using_the_whole_wait : given.an_event_store_subscriptions_service
{
    IEventStoreSubscriptionsManager _subscriptionsManager;
    EventStoreSubscriptionsReadiness _result;

    void Establish()
    {
        _subscriptionsManager = Substitute.For<IEventStoreSubscriptionsManager>();
        _subscriptionsManager
            .WaitUntilSubscribed(Arg.Any<EventStoreSubscriptionId>(), Arg.Any<TimeSpan>())
            .Returns(async _ =>
            {
                await Task.Delay(100);
                throw new TimeoutException();
            });
        _grainFactory.GetGrain<IEventStoreSubscriptionsManager>(Arg.Any<string>()).Returns(_subscriptionsManager);
    }

    async Task Because() => _result = await _service.WaitUntilReady(new WaitForEventStoreSubscriptions
    {
        TargetEventStore = "target-event-store",
        SubscriptionIds = ["first", "second"],
        TimeoutMilliseconds = 20
    });

    [Fact] void should_report_both_as_not_ready() => _result.NotReady.ShouldContainOnly("first", "second");
    [Fact] void should_not_check_the_subscription_after_the_wait_ran_out() =>
        _subscriptionsManager.DidNotReceive().WaitUntilSubscribed(Arg.Is<EventStoreSubscriptionId>(id => id.Value == "second"), Arg.Any<TimeSpan>());
}
