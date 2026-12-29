// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Discovery;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_a_declared_reactor_rename_is_subscribed_under_warn : given.an_event_store_with_a_declared_rename
{
    void Establish() => SetField("_identityDriftPolicy", ArtifactIdentityDriftPolicy.Warn);

    async Task Because() => _exception = await Catch.Exception(_eventStore.RegisterAll);

    [Fact] void should_continue_registration() => _exception.ShouldBeNull();
    [Fact] void should_retain_the_subscribed_finding() => _eventStore.Registration.IdentityDrift.Single().DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Subscribed);
    [Fact] void should_register_event_types() => _eventStore.EventTypes.Received(1).Register();
}
