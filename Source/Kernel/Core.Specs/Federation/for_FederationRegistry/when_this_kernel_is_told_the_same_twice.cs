// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_this_kernel_is_told_the_same_twice : given.a_federation_registry
{
    async Task Because()
    {
        var dial = new FederationDialOptions { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct", Serve = true };
        await _registry.ConfigureDial(dial, false);
        await _registry.ConfigureDial(dial, false);
    }

    [Fact] void should_record_it_once() => _appended.Count.ShouldEqual(1);
}
