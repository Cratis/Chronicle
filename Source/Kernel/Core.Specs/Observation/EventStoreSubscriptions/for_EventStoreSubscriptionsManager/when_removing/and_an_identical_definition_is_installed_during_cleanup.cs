// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

public class and_an_identical_definition_is_installed_during_cleanup : given.a_removal_racing_a_reinstallation
{
    Task Because() => Remove();

    [Fact] async Task should_keep_the_reinstalled_subscription() => (await _observer.GetSubscription()).ShouldEqual(_reinstalled);
}
