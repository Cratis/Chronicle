// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

public class and_a_new_definition_is_installed_during_cleanup : given.a_removal_racing_a_reinstallation
{
    protected override EventStoreSubscriptionDefinition Replacement => base.Replacement with
    {
        EventTypes = [new EventType("8b105049-28b7-4d71-97bc-53c46f0ebb0f", EventTypeGeneration.First)]
    };

    Task Because() => Remove();

    [Fact] async Task should_keep_the_reinstalled_subscription() => (await _observer.GetSubscription()).ShouldEqual(_reinstalled);
}
