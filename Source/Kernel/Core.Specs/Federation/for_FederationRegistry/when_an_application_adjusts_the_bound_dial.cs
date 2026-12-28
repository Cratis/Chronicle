// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_an_application_adjusts_the_bound_dial : given.a_federation_registry
{
    FederationDialOptions? _told;

    async Task Because()
    {
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct", Serve = true }, true);
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Other", Serve = false, ServeEventTypes = ["one"] }, true);
        _told = await _registry.GetToldDial();
    }

    [Fact] void should_record_both_decisions() => _appended.Count.ShouldEqual(2);
    [Fact] void should_adjust_the_logical_source_and_serving() => (_told!.LogicalSource, _told.Serve, _told.ServeEventTypes.Count()).ShouldEqual(("Other", false, 1));
    [Fact] void should_keep_the_binding() => (_told!.EventStore, _told.Namespace).ShouldEqual(("customer", "prod"));
}
