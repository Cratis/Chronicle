// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_this_kernel_is_told_to_dial_and_configuration_dials : given.a_federation_registry
{
    IReadOnlyList<FederationBindingState> _bindings;

    void Establish()
    {
        _options = new()
        {
            Federation = new Cratis.Chronicle.Configuration.Federation
            {
                Dial = new FederationDialOptions { Enabled = true, EventStore = "configured", Namespace = "prod", LogicalSource = "platform" }
            }
        };
        _registry = CreateRegistry();
    }

    async Task Because()
    {
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct" }, false);
        _bindings = await _registry.GetBindings();
    }

    [Fact] void should_record_nothing() => _appended.ShouldBeEmpty();
    [Fact] void should_dial_as_configured() => _bindings.Single(_ => _.Id == FederationDial.BindingId).TargetEventStore.ShouldEqual("configured");
}
