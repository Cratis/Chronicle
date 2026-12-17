// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class with_a_stale_trigger_and_a_concurrent_append : given.a_manager_reading_durable_records
{
    static readonly EventType _second = new("second", 1);
    static readonly EventType _third = new("third", 1);

    async Task Establish()
    {
        await CreateManager();
        _history.Commit(Definition(EventType, _second));
        _history.OnSave = _ =>
        {
            _history.OnSave = null;
            _history.Commit(Definition(_third));
        };
    }

    async Task Because() => await _manager.Add(Definition());

    [Fact]
    async Task should_publish_the_full_union_before_returning()
    {
        var subscriptions = await _manager.GetSubscriptionDefinitions();
        subscriptions.Single().EventTypes.ShouldContainOnly(EventType, _second, _third);
    }
}
