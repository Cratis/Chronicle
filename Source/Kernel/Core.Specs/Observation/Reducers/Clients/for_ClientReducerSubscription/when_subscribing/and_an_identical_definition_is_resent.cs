// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.ClientSubscriptions;
using Cratis.Chronicle.Storage.Observation.Reducers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ClientReducerSubscription.when_subscribing;

public class and_an_identical_definition_is_resent : given.a_client_reducer_subscription_with_a_stored_definition
{
    IReducerDefinitionsStorage _definitions;
    INamespaces _namespaces;

    void Establish()
    {
        _stateStorage.State = _connectionDefinition with { };
        _namespaces = Substitute.For<INamespaces>();
        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        localSiloDetails.SiloAddress.Returns(SiloAddress.FromParsableString("127.0.0.1:11111@1"));
        var storage = ClientSubscriptionFakes.StorageFor(_stateStorage);
        _definitions = storage.GetEventStore("the-event-store").Reducers;

        _subscription = new ClientReducerSubscription(
            new ConnectedObserverKey("the-reducer", "the-event-store", "the-namespace", EventSequenceId.Log, "the-connection"),
            ClientSubscriptionFakes.GrainFactory(_observer, _connectedClients, _namespaces),
            new ReducerDefinitionComparer(),
            localSiloDetails,
            Options.Create(new ChronicleOptions()),
            storage,
            NullLogger<ClientReducerSubscription>.Instance);
    }

    async Task Because() => await _subscription.SetDefinitionAndSubscribe(_connectionDefinition);

    [Fact] Task should_read_the_stored_definition_once() => _definitions.Received(1).Get(Arg.Any<ReducerId>());
    [Fact] Task should_check_for_the_stored_definition_once() => _definitions.Received(1).Has(Arg.Any<ReducerId>());
    [Fact] Task should_not_write_the_definition() => _definitions.DidNotReceive().Save(Arg.Any<ReducerDefinition>());
    [Fact] Task should_not_look_at_the_namespaces() => _namespaces.DidNotReceive().GetAll();
    [Fact] Task should_subscribe_the_client() => WasSubscribed(_connectionDefinition);
}
