// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_an_application_dials_the_system_store : given.a_federation_registry
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_refuse_for_everyone_and_record_nothing(bool restricted)
    {
        var failure = await Catch.Exception(() => _registry.ConfigureDial(new() { Enabled = true, EventStore = "System", Namespace = "Default", LogicalSource = "Direct" }, restricted));

        failure.ShouldBeOfExactType<InvalidFederationBinding>();
        _appended.ShouldBeEmpty();
    }
}
