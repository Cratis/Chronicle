// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Microsoft.Extensions.Options;
using Definition = Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class with_the_first_subscription_using_the_whole_wait : given.a_service_that_can_add
{
    EventStoreSubscriptionsReadiness _result;

    async Task Establish()
    {
        _service = new(_grainFactory, _storage, Options.Create(new ChronicleOptions()), serializer: _committed.Serializer, eventTypes: _eventTypes);
        var first = new Definition("first", Source, []);
        var second = new Definition("second", Source, []);
        _committed.Commit(first);
        _committed.Commit(second);
        await Publish(first);
        await Publish(second);
        _observer.IsSubscriptionEstablished().Returns(async _ =>
        {
            await Task.Delay(350);
            return false;
        });
        _committed.Store.ClearReceivedCalls();
    }

    async Task Because() => _result = await _service.WaitUntilReady(new WaitForEventStoreSubscriptions
    {
        TargetEventStore = Target,
        SubscriptionIds = ["first", "second"],
        TimeoutMilliseconds = 250
    });

    [Fact] void should_report_both_as_not_ready() => _result.NotReady.ShouldContainOnly("first", "second");
    [Fact] void should_not_check_the_subscription_after_the_wait_ran_out() => _committed.Store.DidNotReceive().Get(new("second"));
}
