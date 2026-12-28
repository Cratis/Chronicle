// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_an_application_resends_the_bound_namespace_with_different_casing : given.a_federation_registry
{
    Task Establish() => _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct" }, true);

    Task Because() => _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "Prod", LogicalSource = "Other" }, true);

    [Fact]
    void should_save_the_update_with_the_original_namespace_spelling()
    {
        var saved = (FederationDialConfigured)_appended[^1].Content;
        (saved.EventStore, saved.Namespace, saved.LogicalSource).ShouldEqual(("customer", "prod", "Other"));
    }
}
