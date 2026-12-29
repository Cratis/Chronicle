// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.given;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.given;

public abstract class a_reactor_reconciling_durable_records : a_manager_reading_durable_records
{
    protected readonly EventStoreSubscriptionDefinition _definition = Definition();
    protected EventStoreSubscriptionsReactor _reactor;

    protected virtual IClusterReleases? ClusterReleases => null;

    async Task Establish()
    {
        _releases = ClusterReleases;
        await CreateManager();
        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IEventStoreSubscriptionsManager>("Target", null).Returns(_manager);
        _reactor = new(grains, Substitute.For<IStorage>(), NullLogger<EventStoreSubscriptionsReactor>.Instance, Options.Create(new ChronicleOptions()));
    }

    protected EventContext Commit(object fact) => EventContext.Empty with
    {
        EventStore = "Target",
        EventSourceId = _definition.Identifier.Value,
        SequenceNumber = _history.Commit(_definition.Identifier, fact)
    };
}
