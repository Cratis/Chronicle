// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_an_application_moves_the_bound_dial : given.a_federation_registry
{
    [Theory]
    [InlineData("other", "prod")]
    [InlineData("Customer", "prod")]
    [InlineData("customer", "test")]
    async Task should_refuse_without_naming_the_bound_store_and_record_nothing(string eventStore, string @namespace)
    {
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct" }, true);

        var failure = await Catch.Exception(() => _registry.ConfigureDial(new() { Enabled = true, EventStore = eventStore, Namespace = @namespace, LogicalSource = "Direct" }, true));

        failure.ShouldBeOfExactType<InvalidFederationBinding>();
        failure!.Message.ShouldNotContain("customer");
        _appended.Count.ShouldEqual(1);
        (await _registry.GetToldDial())!.EventStore.ShouldEqual("customer");
    }
}
