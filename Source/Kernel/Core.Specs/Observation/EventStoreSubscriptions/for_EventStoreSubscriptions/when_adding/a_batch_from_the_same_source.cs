// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class a_batch_from_the_same_source : given.a_service_that_can_add
{
    const int BatchSize = 16;
    AddEventStoreSubscriptions _request;
    int _readsBefore;

    async Task Establish()
    {
        var silo = new TestKitSilo();
        silo.AddService(Substitute.For<ILocalSiloDetails>());
        silo.AddService(_storage);
        silo.AddService(_committed.Serializer);

        // No target namespaces need observers. Count the real manager's reconciliation work in isolation.
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetAll().Returns(Array.Empty<EventStoreNamespaceName>());
        silo.AddProbe(_ => namespaces);
        _grainFactory.GetGrain<INamespaces>(Arg.Any<string>()).Returns(namespaces);
        var manager = await silo.CreateGrainAsync<EventStoreSubscriptionsManager>(Target);
        _grainFactory.GetGrain<IEventStoreSubscriptionsManager>(Arg.Any<string>()).Returns(manager);

        _request = new AddEventStoreSubscriptions
        {
            TargetEventStore = Target,
            Subscriptions = Enumerable.Range(1, BatchSize)
                .Select(index => new EventStoreSubscriptionDefinition { Identifier = $"subscription-{index}", SourceEventStore = Source })
                .ToArray()
        };
        _readsBefore = _committed.SystemSequenceReads;
    }

    async Task Because() => await _service.Add(_request);

    [Fact] void should_fold_only_the_current_subscription_during_registration_and_readiness() =>
        _committed.HistoryReadScopes.Count(scope => scope is not null).ShouldEqual(48);

    [Fact] void should_register_the_kernel_event_types_in_the_target_once() => _eventTypes.Received(1).DiscoverAndRegister(Target);

    [Fact] void should_do_only_linear_system_sequence_reads() =>
        (_committed.SystemSequenceReads - _readsBefore).ShouldEqual(207);

    [Fact] async Task should_publish_every_registration() =>
        (await _committed.Store.GetAll()).Count().ShouldEqual(BatchSize);
}
