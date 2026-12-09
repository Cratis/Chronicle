// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.ClientSubscriptions;
using Cratis.Chronicle.Storage.Observation.Reactors;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ClientReactorSubscription.when_subscribing;

public class and_an_identical_definition_is_resent : given.a_client_reactor_subscription_with_a_stored_definition
{
    IReactorDefinitionsStorage _definitions;
    INamespaces _namespaces;

    void Establish()
    {
        _stateStorage.State = _connectionDefinition with { };
        _namespaces = Substitute.For<INamespaces>();
        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        localSiloDetails.SiloAddress.Returns(SiloAddress.FromParsableString("127.0.0.1:11111@1"));
        var storage = ClientSubscriptionFakes.StorageFor(_stateStorage);
        _definitions = storage.GetEventStore("the-event-store").Reactors;

        _subscription = new ClientReactorSubscription(
            new ConnectedObserverKey("the-reactor", "the-event-store", "the-namespace", EventSequenceId.Log, "the-connection"),
            ClientSubscriptionFakes.GrainFactory(_observer, _connectedClients, _namespaces),
            new ReactorDefinitionComparer(),
            localSiloDetails,
            Options.Create(new ChronicleOptions()),
            storage,
            NullLogger<ClientReactorSubscription>.Instance);
    }

    async Task Because() => await _subscription.SetDefinitionAndSubscribe(_connectionDefinition);

    [Fact] Task should_read_the_stored_definition_once() => _definitions.Received(1).Get(Arg.Any<ReactorId>());
    [Fact] Task should_check_for_the_stored_definition_once() => _definitions.Received(1).Has(Arg.Any<ReactorId>());
    [Fact] Task should_not_write_the_definition() => _definitions.DidNotReceive().Save(Arg.Any<ReactorDefinition>());
    [Fact] Task should_not_look_at_the_namespaces() => _namespaces.DidNotReceive().GetAll();
    [Fact] Task should_subscribe_the_client() => WasSubscribed(_connectionDefinition);
}
