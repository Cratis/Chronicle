// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_configuring_a_dial_and_another_silo_takes_the_inbox : given.a_federation_registry
{
    Exception? _failure;

    async Task Because()
    {
        using var otherSilo = CreateRegistry();
        var binding = Binding();
        _beforeDialAppend = () => otherSilo.Bind(binding);
        var dial = new FederationDialOptions
        {
            Enabled = true,
            EventStore = binding.TargetEventStore,
            Namespace = binding.TargetNamespace,
            LogicalSource = binding.LogicalSource
        };
        _failure = await Catch.Exception(() => _registry.ConfigureDial(dial, false));
    }

    [Fact] void should_refuse_to_overwrite_the_other_links_inbox() =>
        (_failure is InvalidFederationBinding, _appended.Count, _appended.FirstOrDefault().Content is FederationPeerBound).ShouldEqual((true, 1, true));
}
