// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_two_silos_configure_different_dial_settings : given.a_federation_registry
{
    int _attempts;
    FederationDialOptions? _currentDial;

    async Task Because()
    {
        using var otherSilo = CreateRegistry();
        _beforeDialAppend = async () =>
        {
            _attempts++;
            if (_attempts == 1)
            {
                await otherSilo.ConfigureDial(new FederationDialOptions { Enabled = true, EventStore = "first" }, false);
            }
        };
        await _registry.ConfigureDial(new FederationDialOptions { Enabled = true, EventStore = "second" }, false);
        _currentDial = await otherSilo.GetToldDial();
    }

    [Fact] void should_retry_and_record_each_decision_once() =>
        (_attempts, _appended.Count, _currentDial?.EventStore).ShouldEqual((3, 2, "second"));
}
