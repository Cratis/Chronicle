// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.TestKit;
using ReadModelsConfiguration = Cratis.Chronicle.Configuration.ReadModels;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

public class a_performing_job_step : Specification
{
    protected TestableHandleEventsForObserver _jobStep;
    protected IPersistentState<HandleEventsForObserverState> _stateStorage;
    protected TestKitSilo _silo = new();
    protected Storage.IStorage _storage;

    /// <summary>The job states read by steps that skip catch-up exclusions.</summary>
    protected IJobStorage _jobStorage;
    protected IObserver _observer;
    protected IObserverServiceClient _observerServiceClient;
    protected IConfigurationForObserverProvider _configurationProvider;
    protected Observers _observersConfig;
    protected ISomeObserverType _observerSubscriber;
    protected IEventCursor _eventCursor;
    protected IEventTypesStorage _eventTypesStorage;
    protected IEventCompliance _eventCompliance;
    protected IEventGenerationRelease _eventGenerationRelease;
    protected IEventSequenceStorage _eventSequenceStorage;
    protected HandleEventsForObserverState _performState;
    protected EventSourceId? _eventSourceIdFilter;
    protected EventSequenceNumber _startSequenceNumber = EventSequenceNumber.Unavailable;
    protected readonly List<HandledBatch> _handledBatches = [];

    protected virtual ReadModelsConfiguration CreateReadModelsConfig() => new();

    protected virtual Cratis.Chronicle.Configuration.Jobs CreateJobsConfig() => new();

    protected virtual TimeProvider CreateTimeProvider() => TimeProvider.System;

    protected static AppendedEvent CreateEvent(EventSequenceNumber sequenceNumber, EventSourceId eventSourceId) =>
        AppendedEvent.EmptyWithEventSequenceNumber(sequenceNumber) with
        {
            Context = EventContext.Empty with
            {
                SequenceNumber = sequenceNumber,
                EventSourceId = eventSourceId
            }
        };

    protected virtual void ConfigureBeforeActivation()
    {
    }

    static IEventTypesStorage EventTypesWithCachedDefinitions()
    {
        var storage = Substitute.For<IEventTypesStorage>();
        storage.GetDefinition(Arg.Any<EventTypeId>()).Returns(call => new EventTypeDefinition(call.Arg<EventTypeId>(), EventTypeOwner.None, false, [], []));
        return storage;
    }

    /// <summary>Provides event storage and the default result for jobs that predate saved exclusions.</summary>
    /// <param name="namespaceStorage">The namespace that owns the sequence and job.</param>
    void ConfigureNamespaceStorage(Storage.IEventStoreNamespaceStorage namespaceStorage)
    {
        namespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_eventSequenceStorage);
        _jobStorage = Substitute.For<IJobStorage>();
        namespaceStorage.Jobs.Returns(_jobStorage);
        _jobStorage.Read<JobStateWithLastHandledEvent>(Arg.Any<JobId>()).Returns(
            Catch<JobStateWithLastHandledEvent, Cratis.Choreography.Storage.Jobs.JobError>.FromError(Cratis.Choreography.Storage.Jobs.JobError.NotFound));
    }

    async Task Establish()
    {
        var eventStoreStorage = Substitute.For<Storage.IEventStoreStorage>();
        var namespaceStorage = Substitute.For<Storage.IEventStoreNamespaceStorage>();
        _eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        _eventTypesStorage = EventTypesWithCachedDefinitions();

        _storage = Substitute.For<Storage.IStorage>();
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(namespaceStorage);
        ConfigureNamespaceStorage(namespaceStorage);
        eventStoreStorage.EventTypes.Returns(_eventTypesStorage);
        _eventTypesStorage.GetFor(Arg.Any<IEnumerable<EventType>>())
            .Returns(Task.FromResult<IEnumerable<EventTypeSchema>>([]));

        _eventCursor = Substitute.For<IEventCursor>();
        _eventCursor.Current.Returns([
            CreateEvent(1UL, "module"),
            CreateEvent(2UL, "feature"),
            CreateEvent(3UL, "module")
        ]);
        var moveNextCount = 0;
        _eventCursor.MoveNext().Returns(_ => Task.FromResult(moveNextCount++ == 0));

        _eventSequenceStorage.GetRange(
            Arg.Do<EventSequenceNumber>(value => _startSequenceNumber = value),
            Arg.Any<EventSequenceNumber>(),
            Arg.Do<EventSourceId?>(value => _eventSourceIdFilter = value),
            Arg.Any<IEnumerable<EventType>>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(_eventCursor));

        var observerKey = new ObserverKey("observer-id", "event-store", "event-store-namespace", EventSequenceId.Log);
        var subscription = new ObserverSubscription(
            "observer-id",
            observerKey,
            [],
            typeof(ISomeObserverType),
            SiloAddress.Zero);
        _observer = Substitute.For<IObserver>();
        _observer.GetEventTypes().Returns(EventTypeSet.Empty);
        _observer.GetSubscription().Returns(subscription);
        _observerSubscriber = Substitute.For<ISomeObserverType>();
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var partition = call.Arg<Key>();
                var events = call.ArgAt<IEnumerable<AppendedEvent>>(1).ToArray();
                _handledBatches.Add(new(partition, events.Select(_ => _.Context.SequenceNumber).ToArray()));
                return Task.FromResult(ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber));
            });

        _silo.AddProbe(_ => _observer);
        _silo.AddProbe(_ => _observerSubscriber);
        _silo.AddService(_storage);
        _silo.AddService(CreateTimeProvider());
        _observerServiceClient = Substitute.For<IObserverServiceClient>();
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), Arg.Any<bool>())
            .Returns(Task.FromResult<IReadOnlyDictionary<SiloAddress, Guid[]>>(new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] }));
        _silo.AddService(_observerServiceClient);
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

        var logger = _silo.AddService(NullLogger<HandleEventsForObserver>.Instance);
        var loggerFactory = Substitute.For<ILoggerFactory>();
        _silo.AddService(loggerFactory);
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(logger);

        _silo.AddService(Options.Create(new ChronicleOptions { ReadModels = CreateReadModelsConfig() }));
        var jobsConfig = CreateJobsConfig();
        var options = Options.Create(new JobsOptions
        {
            StepCheckpointBatchInterval = jobsConfig.StepCheckpointBatchInterval,
            StepCheckpointFlushInterval = jobsConfig.StepCheckpointFlushInterval
        });
        _silo.AddService(options);

        _stateStorage = _silo.AddPersistentStateStorage<HandleEventsForObserverState>(
            nameof(JobStepState),
            Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps);

        _performState = new HandleEventsForObserverState
        {
            ObserverKey = observerKey,
            StartEventSequenceNumber = EventSequenceNumber.First,
            EndEventSequenceNumber = EventSequenceNumber.Max,
            EventObservationState = EventObservationState.Replay,
            LastSuccessfullyHandledEventSequenceNumber = EventSequenceNumber.Unavailable
        };

        _stateStorage.State = _performState;
        ConfigureBeforeActivation();
        _jobStep = await _silo.CreateGrainAsync<TestableHandleEventsForObserver>(
            JobStepId.New(),
            new JobStepKey(JobId.New(), "event-store", "event-store-namespace"));
        _jobStep.SetupForTesting(_observer, subscription);
        _jobStep.GuardStateAccess = true;
    }
}
