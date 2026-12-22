// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_this_kernel_is_told_to_dial : given.a_federation_registry
{
    IReadOnlyList<FederationBindingState> _bindings;
    FederationDialOptions? _told;

    async Task Because()
    {
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct", Serve = true, ServeEventTypes = ["one"] }, false);
        _bindings = await _registry.GetBindings();
        _told = await _registry.GetToldDial();
    }

    [Fact] void should_append_one_event() => _appended.Count.ShouldEqual(1);
    [Fact] void should_append_a_dial_configured_event() => _appended[0].Content.ShouldBeOfExactType<FederationDialConfigured>();
    [Fact] void should_add_the_binding_of_the_dialer_link() => _bindings.Single(_ => _.Id == FederationDial.BindingId).LogicalSource.ShouldEqual("Direct");
    [Fact] void should_target_the_local_store_it_was_told() => _bindings.Single(_ => _.Id == FederationDial.BindingId).TargetEventStore.ShouldEqual("customer");
    [Fact] void should_remember_that_it_serves() => _told!.Serve.ShouldBeTrue();
    [Fact] void should_remember_what_it_serves() => _told!.ServeEventTypes.ToArray().ShouldEqual(["one"]);
}
