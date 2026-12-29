// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Registration = Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;

public class a_service_that_can_add : an_event_store_subscriptions_service
{
    protected const string Target = "target-event-store";
    protected const string Source = "source-event-store";
    protected IEventSequence _eventSequence;
    protected IEventStoreSubscriptionsManager _subscriptionsManager;
    protected IObserver _observer;
    internal CommittedSubscriptionEvents _committed;

    protected virtual IKernelEventProof? RegistrationProof => null;
    protected virtual IClusterReleases? ClusterReleases => null;
    private protected virtual ILogger<Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions>? Logger => null;

    void Establish()
    {
        var store = _storage.GetEventStore(Target);
        _committed = new(store, Target);
        _service = new(
            _grainFactory,
            _storage,
            Options.Create(new ChronicleOptions { Observers = new() { SubscriptionReadyTimeout = 0 } }),
            serializer: _committed.Serializer,
            eventTypes: _eventTypes,
            logger: Logger,
            clusterReleases: ClusterReleases);

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([EventStoreNamespaceName.Default]);
        _grainFactory.GetGrain<INamespaces>(Arg.Any<string>()).Returns(namespaces);
        _observer = Substitute.For<IObserver>();
        _observer.IsSubscriptionEstablished().Returns(true);
        _grainFactory.GetGrain<IObserver>(Arg.Any<string>()).Returns(_observer);

        _eventSequence = Substitute.For<IEventSequence>();
        _grainFactory.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(_eventSequence);
        _eventSequence.Append(Arg.Any<EventSourceId>(), Arg.Any<object>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<IEnumerable<Tag>>(), Arg.Any<EventSourceType>(), Arg.Any<EventStreamType>(), Arg.Any<EventStreamId>())
            .Returns(call => AppendResult.Success(CorrelationId.New(), _committed.Commit(new EventStoreSubscriptionId(call.Arg<EventSourceId>().Value), call[1]!)));

        _subscriptionsManager = Substitute.For<IEventStoreSubscriptionsManager>();
        _subscriptionsManager.TryTouch(Arg.Any<EventStoreSubscriptionId>(), Arg.Any<EventSequenceNumber>()).Returns(true);
        _subscriptionsManager.Add(Arg.Any<Registration>()).Returns(async call =>
        {
            var history = new EventStoreSubscriptionHistory(store, _committed.Serializer, RegistrationProof);
            var committed = await history.Read(call.Arg<Registration>().Identifier);
            if (committed.Definition is { } definition)
            {
                await Publish(definition);
            }
        });
        _grainFactory.GetGrain<IEventStoreSubscriptionsManager>(Arg.Any<string>()).Returns(_subscriptionsManager);
    }

    protected static AddEventStoreSubscriptions Request(string source = Source, params Contracts.Events.EventType[] eventTypes) => new()
    {
        TargetEventStore = Target,
        Subscriptions = [new() { Identifier = "test-subscription-id", SourceEventStore = source, EventTypes = eventTypes }]
    };

    protected async Task Publish(Registration definition)
    {
        await _committed.Store.Save(definition);
        _observer.GetSubscription().Returns(ObserverSubscription.Unsubscribed with
        {
            ObserverId = new ObserverId($"{definition.Identifier}->{Target}"),
            EventTypes = [.. definition.EventTypes],
            GenerationDelivery = definition.GenerationDelivery,
            SubscriberType = typeof(IEventStoreSubscriptionObserverSubscriber),
            Arguments = Target
        });
    }

    protected IEnumerable<EventStoreSubscriptionAdded> AppendedRegistrations() =>
        _eventSequence.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<EventStoreSubscriptionAdded>();
}
