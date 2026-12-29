// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ClientReducerSubscription.when_subscribing;

public class and_the_state_is_stored_in_an_external_service_that_cannot_be_replayed : given.a_client_reducer_subscription_with_a_stored_definition
{
    protected override ReadModelDefinition? StoredReadModel => new(
        "the-read-model",
        "the-read-model",
        "The read model",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Reducer,
        "the-reducer",
        new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: new("CustomersApi", "Put", Read: "Get", Replay: ExternalServiceReplay.None)),
        new Dictionary<ReadModelGeneration, Schemas.JsonSchema>(),
        []);

    Task Because() => _subscription.SetDefinitionAndSubscribe(_connectionDefinition);

    [Fact]
    Task should_subscribe_the_observer_as_not_replayable() => _observer.Received(1).Subscribe<IReducerObserverSubscriber>(
        Concepts.Observation.ObserverType.Reducer,
        Arg.Any<Concepts.Events.EventTypeSet>(),
        Arg.Any<SiloAddress>(),
        Arg.Any<object?>(),
        false,
        Arg.Any<Concepts.Observation.ObserverFilters?>(),
        Arg.Any<bool>(),
        Arg.Any<bool>());
}
