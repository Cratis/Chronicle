// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.for_FederationConsumerKeeper;

public class when_told_to_dial : given.a_link_pump
{
    IGrainFactory _grains;
    IFederationConsumer _consumer;
    FederationConsumerKeeper _keeper;

    void Establish()
    {
        _grains = Substitute.For<IGrainFactory>();
        _consumer = Substitute.For<IFederationConsumer>();
        _grains.GetGrain<IFederationConsumer>(BindingId, null).Returns(_consumer);
        _registry.GetToldDial().Returns(new FederationDialOptions { Enabled = true, EventStore = "customer", LogicalSource = "Direct" });
        var notConfigured = Options.Create(new ChronicleOptions());
        _keeper = new(_grains, NullLogger<FederationConsumerKeeper>.Instance, notConfigured, _registry);
    }

    async Task Because() => await _keeper.Reconcile();

    [Fact] void should_keep_the_consumers_running() => _consumer.Received(1).Ensure();
}
