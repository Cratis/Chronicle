// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_an_administrator_moves_the_bound_dial : given.a_federation_registry
{
    FederationDialOptions? _told;

    async Task Because()
    {
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct" }, true);
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "other", Namespace = "test", LogicalSource = "Direct" }, false);
        _told = await _registry.GetToldDial();
    }

    [Fact] void should_move_the_binding() => (_told!.EventStore, _told.Namespace).ShouldEqual(("other", "test"));
}
