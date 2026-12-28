// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_two_silos_first_bind_the_dial_to_different_stores : given.a_federation_registry
{
    Exception? _failure;
    FederationDialOptions? _told;

    async Task Because()
    {
        using var otherSilo = CreateRegistry();
        _beforeDialAppend = async () =>
        {
            _beforeDialAppend = null;
            await otherSilo.ConfigureDial(new() { Enabled = true, EventStore = "first", Namespace = "prod", LogicalSource = "Direct" }, true);
        };
        _failure = await Catch.Exception(() => _registry.ConfigureDial(new() { Enabled = true, EventStore = "second", Namespace = "prod", LogicalSource = "Direct" }, true));
        _told = await _registry.GetToldDial();
    }

    [Fact] void should_refuse_the_loser() => _failure.ShouldBeOfExactType<InvalidFederationBinding>();
    [Fact] void should_keep_the_winners_binding() => _told!.EventStore.ShouldEqual("first");
    [Fact] void should_record_only_the_winner() => _appended.Count.ShouldEqual(1);
}
