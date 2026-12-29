// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_waiting_until_ready;

public class with_one_subscription_not_ready_in_time : given.a_service_that_can_add
{
    EventStoreSubscriptionsReadiness _result;

    async Task Establish()
    {
        _service = new(_grainFactory, _storage, Options.Create(new ChronicleOptions { Observers = new() { SubscriptionReadyTimeout = 1 } }), serializer: _committed.Serializer, eventTypes: _eventTypes);
        var ready = new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition("ready", Source, []);
        _committed.Commit(ready);
        await Publish(ready);
    }

    async Task Because() => _result = await _service.WaitUntilReady(new WaitForEventStoreSubscriptions
    {
        TargetEventStore = Target,
        SubscriptionIds = ["ready", "slow", "ready"],
        TimeoutMilliseconds = 60_000
    });

    [Fact] void should_report_only_the_subscription_that_was_not_ready() => _result.NotReady.ShouldContainOnly("slow");
    [Fact] void should_check_the_ready_observer_only_once() => _observer.Received(1).IsSubscriptionEstablished();
}
