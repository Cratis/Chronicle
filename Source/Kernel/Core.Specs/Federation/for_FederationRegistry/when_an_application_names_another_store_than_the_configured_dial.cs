// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_an_application_names_another_store_than_the_configured_dial : given.a_federation_registry
{
    Exception? _failure;
    Exception? _sameFailure;

    void Establish()
    {
        _options = new()
        {
            Federation = new Cratis.Chronicle.Configuration.Federation
            {
                Dial = new FederationDialOptions { Enabled = true, EventStore = "pinned", Namespace = "prod", LogicalSource = "Configured" }
            }
        };
        _registry = CreateRegistry();
    }

    async Task Because()
    {
        _failure = await Catch.Exception(() => _registry.ConfigureDial(new() { Enabled = true, EventStore = "other", Namespace = "prod", LogicalSource = "Direct" }, true));
        _sameFailure = await Catch.Exception(() => _registry.ConfigureDial(new() { Enabled = true, EventStore = "pinned", Namespace = "prod", LogicalSource = "Direct" }, true));
    }

    [Fact] void should_refuse_another_store() => _failure.ShouldBeOfExactType<InvalidFederationBinding>();
    [Fact] void should_not_name_the_pinned_store() => _failure!.Message.ShouldNotContain("pinned");
    [Fact] void should_accept_the_pinned_store() => _sameFailure.ShouldBeNull();
    [Fact] void should_record_nothing_as_configuration_wins() => _appended.ShouldBeEmpty();
}
