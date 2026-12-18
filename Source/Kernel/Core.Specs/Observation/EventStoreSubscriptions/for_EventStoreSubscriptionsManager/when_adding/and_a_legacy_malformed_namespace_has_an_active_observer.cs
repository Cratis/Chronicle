// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_a_legacy_malformed_namespace_has_an_active_observer : given.a_manager_over_several_namespaces
{
    void Establish()
    {
        // An observer that predates the refusal of comma names is already running in the source.
        _sourceHas.Add(Malformed);
        _observersAreSubscribed = true;
    }

    async Task Because() => await _manager.Add(DefinitionFor());

    [Fact] void should_revoke_the_malformed_namespace_observer() => _observers[KeyFor(Malformed)].Received(1).UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>());
    [Fact] void should_keep_the_well_formed_namespaces() => WasSubscribed("Tenant1").ShouldBeFalse();
}
