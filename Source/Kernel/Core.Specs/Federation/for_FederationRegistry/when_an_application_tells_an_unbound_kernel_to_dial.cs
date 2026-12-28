// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_an_application_tells_an_unbound_kernel_to_dial : given.a_federation_registry
{
    FederationDialOptions? _told;

    async Task Because()
    {
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct" }, true);
        _told = await _registry.GetToldDial();
    }

    [Fact] void should_bind_the_event_store_and_namespace() => (_told!.EventStore, _told.Namespace).ShouldEqual(("customer", "prod"));
    [Fact] void should_record_the_binding_once() => _appended.Count.ShouldEqual(1);
}
