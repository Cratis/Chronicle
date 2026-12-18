// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

public class a_subscription : given.a_committed_subscription_being_removed
{
    Task Because() => _manager.Remove(_id);

    [Fact] async Task should_unsubscribe_observer() => (await _observer.GetSubscription()).IsSubscribed.ShouldBeFalse();
}
