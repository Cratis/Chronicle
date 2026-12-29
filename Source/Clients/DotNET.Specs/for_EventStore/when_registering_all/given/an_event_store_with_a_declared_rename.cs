// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Discovery;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Serialization;
using Cratis.Traces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf.Grpc;
using FormerlyKnownAs = Cratis.Chronicle.Observation.FormerlyKnownAsAttribute;

namespace Cratis.Chronicle.for_EventStore.when_registering_all.given;

public class an_event_store_with_a_declared_rename : an_event_store_with_a_projection_that_cannot_be_built
{
    protected const string FormerId = "Original.SendEmail";
    protected const string CurrentId = "New.SendNotification";
    protected TimeProvider _driftClock = TimeProvider.System;
    protected ILogger _diagnosticLogger;
    protected Exception? _exception;

    async Task Establish()
    {
        var eventTypes = _eventStore.EventTypes;
        eventTypes.All.Returns([]);
        var reactorEventTypes = new EventTypesForSpecifications([typeof(NotificationRequested)]);
        _clientArtifacts.Reactors.Returns([typeof(SendNotification)]);
        var connection = Substitute.For<Connections.IChronicleConnection, Contracts.IChronicleServicesAccessor>();
        connection.Lifecycle.Returns(_connectionLifecycle);
        ((Contracts.IChronicleServicesAccessor)connection).Services.Returns(_servicesAccessor.Services);
        var store = Substitute.For<IEventStore>();
        store.Connection.Returns(connection);
        store.Name.Returns(_eventStore.Name);
        store.Namespace.Returns(_eventStore.Namespace);
        store.EventTypes.Returns(reactorEventTypes);
        var reactors = new Reactors.Reactors(
            store,
            reactorEventTypes,
            _clientArtifacts,
            Substitute.For<IServiceProvider>(),
            Substitute.For<IClientArtifactsActivator>(),
            Substitute.For<IActivateReactorMiddlewares>(),
            Substitute.For<IEventSerializer>(),
            Substitute.For<ICausationManager>(),
            Substitute.For<IIdentityProvider>(),
            Substitute.For<IActivitySource<Reactors.Reactors>>(),
            Substitute.For<IReactorSideEffectHandlers>(),
            Substitute.For<IReactorContextValuesBuilder>(),
            new ReactorMethodArgumentsResolver(),
            NullLogger<Reactors.Reactors>.Instance,
            NullLoggerFactory.Instance);
        await reactors.Discover();
        var builder = new DiscoveryReportBuilder(eventTypes, new Constraints(store, []), reactors, _eventStore.Reducers, (Projections.Projections)_projections, new DefaultNamingPolicy());
        SetField("_discoveryReportBuilder", builder);
        _diagnosticLogger = Substitute.For<ILogger>();
        _diagnosticLogger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        SetField("_identityDriftDetector", new ArtifactIdentityDriftDetector(_servicesAccessor, _eventStore.Name, _eventStore.Namespace, eventTypes, _diagnosticLogger, _driftClock));
        _servicesAccessor.Services.Observers.GetObservers(Arg.Any<AllObserversRequest>(), Arg.Any<CallContext>()).Returns([
            new ObserverInformation { Id = FormerId, Type = ObserverType.Reactor, Owner = ObserverOwner.Client, EventSequenceId = "event-log" }
        ]);
        _servicesAccessor.Services.EventTypes.AllEventTypes(Arg.Any<AllEventTypesRequest>(), Arg.Any<CallContext>()).Returns(QueryResult<IEnumerable<EventTypeDetailsResponse>>.Success(Guid.NewGuid(), []));
        _servicesAccessor.Services.Observers.GetObserverInformation(Arg.Any<GetObserverInformationRequest>(), Arg.Any<CallContext>()).Returns(new ObserverInformation { IsSubscribed = true });
    }

    [EventType("notification-requested")]
    public record NotificationRequested;

    [Reactor(CurrentId)]
    [FormerlyKnownAs(FormerId)]
    public class SendNotification : IReactor
    {
        public Task Handle(NotificationRequested @event) => Task.CompletedTask;
    }
}
