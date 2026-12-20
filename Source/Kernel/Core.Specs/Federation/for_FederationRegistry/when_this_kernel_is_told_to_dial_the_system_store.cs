// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_this_kernel_is_told_to_dial_the_system_store : given.a_federation_registry
{
    Exception _result;

    async Task Because() => _result = await Catch.Exception(() => _registry.ConfigureDial(new() { Enabled = true, EventStore = "system", Namespace = "Default", LogicalSource = "Direct" }));

    [Fact] void should_refuse() => _result.ShouldBeOfExactType<InvalidFederationBinding>();
    [Fact] void should_record_nothing() => _appended.ShouldBeEmpty();
}
