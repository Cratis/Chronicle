// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ClientReducerSubscription.when_subscribing;

public class and_the_definition_is_removed_meanwhile : given.a_client_reducer_subscription_with_a_stored_definition
{
    void Establish()
    {
        _stateStorage.State = _connectionDefinition;
        _observer.When(observer => observer.Subscribe<IReducerObserverSubscriber>(ObserverType.Reducer, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), _client))
            .Do(_ => _stateStorage.State = null!);
    }

    Task Because() => _subscription.SetDefinitionAndSubscribe(_connectionDefinition);

    [Fact] void should_keep_the_registered_definition_available() => _stateStorage.State.ShouldEqual(_connectionDefinition);
}
