// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_two_silos_configure_the_same_dial_settings : given.a_federation_registry
{
    async Task Because()
    {
        using var otherSilo = CreateRegistry();
        var dial = new FederationDialOptions { Enabled = true, EventStore = "customer" };
        _beforeDialAppend = async () =>
        {
            _beforeDialAppend = null;
            await otherSilo.ConfigureDial(dial, false);
        };
        await _registry.ConfigureDial(dial, false);
    }

    [Fact] void should_record_the_same_decision_only_once() => _appended.Count.ShouldEqual(1);
}
