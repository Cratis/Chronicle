// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.for_FederationConsumerKeeper;

public class when_nothing_tells_it_to_dial : given.a_link_pump
{
    IGrainFactory _grains;
    IFederationConsumer _consumer;
    FederationConsumerKeeper _keeper;

    void Establish()
    {
        _grains = Substitute.For<IGrainFactory>();
        _consumer = Substitute.For<IFederationConsumer>();
        _grains.GetGrain<IFederationConsumer>(BindingId, null).Returns(_consumer);
        _keeper = new(_grains, NullLogger<FederationConsumerKeeper>.Instance, Options.Create(new ChronicleOptions()), _registry);
    }

    async Task Because() => await _keeper.Reconcile();

    [Fact] void should_run_no_consumer() => _consumer.DidNotReceive().Ensure();
}
