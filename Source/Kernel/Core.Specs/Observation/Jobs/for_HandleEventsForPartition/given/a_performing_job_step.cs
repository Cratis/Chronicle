// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.given;

public class a_performing_job_step : Specification
{
    protected TestableHandleEventsForPartition _jobStep;
    protected IPersistentState<HandleEventsForPartitionState> _stateStorage;
    protected TestKitSilo _silo = new();
    protected Storage.IStorage _storage;
    protected IObserver _observer;
    protected IObserverServiceClient _observerServiceClient;
    protected ISomeObserverType _observerSubscriber;
    protected IConfigurationForObserverProvider _configurationProvider;
    protected Observers _observersConfig;
    protected IEventCursor _eventCursor;
    protected IEventTypesStorage _eventTypesStorage;
    protected IEventCompliance _eventCompliance;
    protected IEventGenerationRelease _eventGenerationRelease;
    protected IClusterReleases _clusterReleases;
    protected HandleEventsForPartitionState _performState;
    protected static readonly EventSequenceNumber first_event_sequence_number = 42ul;

    internal StructuredWarningCapture<HandleEventsForPartition> WarningCapture { get; } = new();

    static IEventTypesStorage EventTypesWithCachedDefinitions()
    {
        var storage = Substitute.For<IEventTypesStorage>();
        storage.GetDefinition(Arg.Any<EventTypeId>()).Returns(call => new EventTypeDefinition(call.Arg<EventTypeId>(), EventTypeOwner.None, false, [], []));
        return storage;
    }

    async Task Establish()
    {
        var eventStoreStorage = Substitute.For<Storage.IEventStoreStorage>();
        var namespaceStorage = Substitute.For<Storage.IEventStoreNamespaceStorage>();
        var eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        _eventTypesStorage = EventTypesWithCachedDefinitions();

        _storage = Substitute.For<Storage.IStorage>();
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(namespaceStorage);
        namespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(eventSequenceStorage);
        eventStoreStorage.EventTypes.Returns(_eventTypesStorage);
        _eventTypesStorage.GetFor(Arg.Any<IEnumerable<EventType>>())
            .Returns(Task.FromResult<IEnumerable<EventTypeSchema>>([]));

        _eventCursor = Substitute.For<IEventCursor>();
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(first_event_sequence_number)]);
        var moveNextCount = 0;
        _eventCursor.MoveNext().Returns(_ => Task.FromResult(moveNextCount++ == 0));

        eventSequenceStorage.GetRange(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId>(),
            Arg.Any<IEnumerable<EventType>>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(_eventCursor));

        var subscription = new ObserverSubscription(
            "observer-id",
            new ObserverKey("observer-id", "event-store", "event-store-namespace", EventSequenceId.Log),
            [],
            typeof(ISomeObserverType),
            SiloAddress.Zero);
        _observer = Substitute.For<IObserver>();
        _observer.CanResumeFailedPartition(Arg.Any<Concepts.Keys.Key>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>()).Returns(true);
        _observer.GetEventTypes().Returns(EventTypeSet.Empty);
        _observer.GetSubscription().Returns(subscription);
        _observerSubscriber = Substitute.For<ISomeObserverType>();

        _silo.AddProbe(_ => _observer);
        _silo.AddProbe(_ => _observerSubscriber);
        RegisterStorageServices();
        _silo.AddService<TimeProvider>(TimeProvider.System);
        _silo.AddService(Substitute.For<IJobStepThrottle>());
        _silo.AddService<IObserverSubscriberSelector>(new RoundRobinObserverSubscriberSelector());

        _observersConfig = new Observers();
        _configurationProvider = Substitute.For<IConfigurationForObserverProvider>();
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(_ => _observersConfig);
        _silo.AddService(_configurationProvider);

        _eventCompliance = Substitute.For<IEventCompliance>();
        _eventCompliance
            .Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(callInfo => Task.FromResult(callInfo.Arg<IEnumerable<AppendedEvent>>().ToArray()));
        _silo.AddService(_eventCompliance);
        _eventGenerationRelease = Substitute.For<IEventGenerationRelease>();
        _silo.AddService(_eventGenerationRelease);
        _eventCompliance
            .ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(call => _eventCompliance.Release(call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<IDictionary<EventType, EventTypeSchema>>()));
        _eventGenerationRelease
            .ReleaseForDelivery(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call => _eventGenerationRelease.Release(call.Arg<EventStoreName>(), call.Arg<IEnumerable<EventType>>(), call.Arg<IDictionary<EventType, EventTypeSchema>>(), call.Arg<IEnumerable<AppendedEvent>>()));
        _clusterReleases = Substitute.For<IClusterReleases>();
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([], 0, 0));
        _silo.AddService(_clusterReleases);

        _silo.AddService<ILogger<HandleEventsForPartition>>(WarningCapture);
        var loggerFactory = Substitute.For<ILoggerFactory>();
        _silo.AddService(loggerFactory);
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(WarningCapture);

        _stateStorage = _silo.AddPersistentStateStorage<HandleEventsForPartitionState>(
            nameof(JobStepState),
            Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps);

        _performState = new HandleEventsForPartitionState
        {
            ObserverKey = new ObserverKey("observer-id", "event-store", "event-store-namespace", EventSequenceId.Log),
            Partition = "some-partition",
            StartEventSequenceNumber = EventSequenceNumber.First,
            EndEventSequenceNumber = EventSequenceNumber.Max,
            EventObservationState = EventObservationState.Initial,
            LastSuccessfullyHandledEventSequenceNumber = EventSequenceNumber.Unavailable
        };

        _jobStep = await _silo.CreateGrainAsync<TestableHandleEventsForPartition>(
            JobStepId.New(),
            new JobStepKey(JobId.New(), "event-store", "event-store-namespace"));
        _jobStep.SetupForTesting(_observer, _observerSubscriber, "some-partition", subscription);
    }

    void RegisterStorageServices()
    {
        _silo.AddService(_storage);
        _observerServiceClient = Substitute.For<IObserverServiceClient>();
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), Arg.Any<bool>())
            .Returns(Task.FromResult<IReadOnlyDictionary<SiloAddress, Guid[]>>(new Dictionary<SiloAddress, Guid[]>()));
        _silo.AddService(_observerServiceClient);
    }
}
