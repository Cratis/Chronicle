// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;

public class an_event_store_subscriptions_service : Specification
{
    internal Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions _service;
    protected IGrainFactory _grainFactory;
    protected IStorage _storage;
    protected IEventTypes _eventTypes;
    protected readonly List<EventStoreName> _eventStores = ["target", "source", "target-event-store", "source-event-store"];

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _storage = Substitute.For<IStorage>();
        _eventTypes = Substitute.For<IEventTypes>();
        _storage.GetEventStores().Returns(_ => Task.FromResult<IEnumerable<EventStoreName>>(_eventStores));
        _service = new Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions(_grainFactory, _storage, Options.Create(new ChronicleOptions()), Substitute.For<IEventSerializer>(), _eventTypes);
    }
}
