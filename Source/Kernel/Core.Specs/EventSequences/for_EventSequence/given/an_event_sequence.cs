// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Supervision;
using Cratis.Metrics;
using Cratis.Monads;
using Cratis.Traces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute.Extensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class an_event_sequence : Specification
{
    protected static readonly EventStoreName EventStore = "test-store";
    protected static readonly EventStoreNamespaceName EventStoreNamespace = "test-namespace";
    protected IEventTypeSchemaCache _schemaCache = new OwnGenerationSchemaCache();

    protected TestKitSilo _silo = new();
    protected EventSequence _eventSequence;
    protected EventSequenceKey _eventSequenceKey;
    protected EventSourceId _eventSourceId;
    protected EventType _eventType;

    protected List<EventSequenceNumber> _constraintIndexSequenceNumbers;
    protected EventSequenceNumber _appendedSequenceNumber;
    protected IEnumerable<Causation> _appendedCausation = [];
    protected global::Orleans.Core.IStorage<EventSequenceState> _stateStorage;

    protected IStorage _storage;
    protected IReservedEventSequenceIds _reservedEventSequenceIds = Substitute.For<IReservedEventSequenceIds>();
    protected ISiloSupervisor _supervisor = Substitute.For<ISiloSupervisor>();
    protected IEventStoreStorage _eventStoreStorage;
    protected IEventStoreNamespaceStorage _namespaceStorage;
    protected IEventSequenceStorage _eventSequenceStorage;
    protected IEventTypesStorage _eventTypesStorage;
    protected IIdentityStorage _identityStorage;
    protected IConstraintValidationFactory _constraintValidationFactory;
    protected IConstraintValidation _constraintValidation;
    protected IConstraintValidation _currentValidation;
    protected IEventTypeMigrations _eventTypeMigrations;
    protected IEventHashCalculator _eventHashCalculator = Substitute.For<IEventHashCalculator>();
    protected IPatternCapture _patternCapture;
    protected IJsonSchemaMetadataManager _complianceManager;
    protected IExpandoObjectConverter _expandoObjectConverter;
    protected RecordingConstraintValidator _recordingValidator;
    protected INamespaces _namespaces;
    protected IAppendedEventsQueues _appendedEventsQueues;
    protected IConstraints _constraintsGrain;
    protected IJobsManager _jobsManager;
    protected List<IConstraintDefinition> _registeredConstraints;
    protected ILogger<EventSequence> _eventSequenceLogger = NullLogger<EventSequence>.Instance;

    protected virtual TimeProvider EventTimeProvider => TimeProvider.System;
    protected virtual Telemetry Telemetry => new();
    protected virtual EventSequenceId SequenceId => EventSequenceId.Log;
    protected virtual EventStoreNamespaceName Namespace => EventStoreNamespace;
    protected virtual NamespaceIncarnationId? ActivationIncarnation => null;

    protected virtual IEventSequenceStorage CreateEventSequenceStorage() => Substitute.For<IEventSequenceStorage>();
    protected long StateWrites => _silo.StorageStats<EventSequence, EventSequenceState>().Writes;
    protected virtual int StatePersistenceInterval => 1000;
    protected virtual CausationPropertyRetention CausationPropertyRetention => CausationPropertyRetention.Retain;

    /// <summary>
    /// Gets the interval the constraints-version check is throttled to. Zero — the default for specs — checks on
    /// every append, so specs about picking up constraint changes do not have to wait out a production interval.
    /// </summary>
    protected virtual TimeSpan ConstraintsVersionCheckInterval => TimeSpan.Zero;
    protected virtual Configuration.ConstraintIndexRepairOptions ConstraintIndexRepairConfiguration => new();
    protected virtual Configuration.Features FeaturesConfiguration => new();

    static IEventTypesStorage EventTypesWithCachedDefinitions()
    {
        var storage = Substitute.For<IEventTypesStorage>();
        storage.GetDefinition(Arg.Any<EventTypeId>()).Returns(call => new EventTypeDefinition(call.Arg<EventTypeId>(), EventTypeOwner.None, false, [], []));
        return storage;
    }

    async Task Establish()
    {
        _eventSequenceKey = new EventSequenceKey(SequenceId, EventStore, Namespace);
        _eventSourceId = "some-event-source";
        _eventType = new EventType("some-event", EventTypeGeneration.First);
        _appendedSequenceNumber = EventSequenceNumber.Unavailable;
        _constraintIndexSequenceNumbers = [];
        _recordingValidator = new RecordingConstraintValidator(_constraintIndexSequenceNumbers);

        _storage = Substitute.For<IStorage>();
        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _eventSequenceStorage = CreateEventSequenceStorage();
        _eventTypesStorage = EventTypesWithCachedDefinitions();
        _identityStorage = Substitute.For<IIdentityStorage>();
        _constraintValidationFactory = Substitute.For<IConstraintValidationFactory>();
        _constraintValidation = Substitute.For<IConstraintValidation>();
        _eventTypeMigrations = Substitute.For<IEventTypeMigrations>();
        _patternCapture = Substitute.For<IPatternCapture>();
        _complianceManager = Substitute.For<IJsonSchemaMetadataManager>();
        _expandoObjectConverter = Substitute.For<IExpandoObjectConverter>();

        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(_eventStoreStorage);
        _eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(_namespaceStorage);
        _eventStoreStorage.EventTypes.Returns(_eventTypesStorage);
        _namespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_eventSequenceStorage);
        _namespaceStorage.Identities.Returns(_identityStorage);

        _eventTypesStorage.GetFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>())
            .Returns(new EventTypeSchema(_eventType, EventTypeOwner.Server, EventTypeSource.Code, new JsonSchema()));

        _identityStorage.GetFor(Arg.Any<Identity>()).Returns(ImmutableList<IdentityId>.Empty);

        _complianceManager.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<JsonObject>())
            .Returns(_ => Task.FromResult(new JsonObject()));
        _expandoObjectConverter.ToExpandoObject(Arg.Any<JsonObject>(), Arg.Any<JsonSchema>())
            .Returns(_ => new ExpandoObject());
        _eventTypeMigrations.MigrateToAllGenerations(Arg.Any<EventStoreName>(), Arg.Any<EventType>(), Arg.Any<JsonObject>(), Arg.Any<ExpandoObject>())
            .Returns(call => new Dictionary<EventTypeGeneration, ExpandoObject>
            {
                [call.ArgAt<EventType>(1).Generation] = call.ArgAt<ExpandoObject>(3)
            });

        _currentValidation = _constraintValidation;
        _constraintValidationFactory.Create(Arg.Any<EventSequenceKey>()).Returns(_ => _currentValidation);
        _constraintValidation.Establish(
            Arg.Any<EventSourceId>(),
            Arg.Any<EventTypeId>(),
            Arg.Any<ExpandoObject>(),
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<ConstraintBatchClaims?>(),
            Arg.Any<Subject?>(),
            Arg.Any<IReadOnlyCollection<string>?>())
            .Returns(callInfo => new ConstraintValidationContext(
                [_recordingValidator],
                callInfo.ArgAt<EventSourceId>(0),
                callInfo.ArgAt<EventTypeId>(1),
                callInfo.ArgAt<ExpandoObject>(2)));

        ConfigureSingleAppend();
        ConfigureReadBack();

        _namespaces = Substitute.For<INamespaces>();
        _namespaces.EnsureCanonical(Arg.Any<EventStoreNamespaceName>()).Returns(_ => _.Arg<EventStoreNamespaceName>());
        _namespaces.GetCanonical(Arg.Any<EventStoreNamespaceName>()).Returns(_ => (EventStoreNamespaceName?)_.Arg<EventStoreNamespaceName>());
        _appendedEventsQueues = Substitute.For<IAppendedEventsQueues>();

        _registeredConstraints = [];
        _constraintsGrain = Substitute.For<IConstraints>();
        _constraintsGrain.GetDefinitions().Returns(_ => _registeredConstraints.ToArray());
        _constraintsGrain.GetVersion().Returns(_ => ConstraintDefinitionComparison.ComputeVersion(_registeredConstraints));
        _jobsManager = Substitute.For<IJobsManager>();

        ConfigureSilo();
        _stateStorage = _silo.StorageManager.GetStorage<EventSequenceState>(typeof(EventSequence).FullName!);
        _stateStorage.State = new EventSequenceState { ConstraintIndexWatermark = EventSequenceNumber.First, ActivationIncarnation = ActivationIncarnation };

        _eventSequence = await CreateEventSequence();
        _eventSequence?.ConstraintIndexRetryJitterSample = () => 0.5;
    }

    /// <summary>
    /// Lets another writer hold every slot, so a sequence number that storage reports as taken is a real collision.
    /// </summary>
    void ConfigureReadBack() => _eventSequenceStorage.ReadBackAppend(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CancellationToken>())
        .Returns(call => Task.FromResult<IEventCursor>(new Storage.InMemory.EventSequences.EventCursor(
        [
            new AppendedEvent(
                EventContext.From(EventStore, EventStoreNamespace, new EventType("AnotherWritersEvent", EventTypeGeneration.First), EventSourceType.Default, EventSourceId.New(), EventStreamType.All, EventStreamId.Default, call.ArgAt<EventSequenceNumber>(0), CorrelationId.New()),
                new ExpandoObject())
        ])));

    void ConfigureSingleAppend() => _eventSequenceStorage.Append(
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<EventSourceType>(),
        Arg.Any<EventSourceId>(),
        Arg.Any<EventStreamType>(),
        Arg.Any<EventStreamId>(),
        Arg.Any<EventType>(),
        Arg.Any<CorrelationId>(),
        Arg.Any<IEnumerable<Causation>>(),
        Arg.Any<IEnumerable<IdentityId>>(),
        Arg.Any<IEnumerable<Tag>>(),
        Arg.Any<DateTimeOffset>(),
        Arg.Any<IDictionary<EventTypeGeneration, ExpandoObject>>(),
        Arg.Any<IDictionary<EventTypeGeneration, EventHash>>(),
        Arg.Any<Subject?>())
        .Returns(callInfo =>
        {
            var sequenceNumber = callInfo.ArgAt<EventSequenceNumber>(0);
            _appendedSequenceNumber = sequenceNumber;
            _appendedCausation = [.. callInfo.ArgAt<IEnumerable<Causation>>(7)];
            var appendedEvent = new AppendedEvent(
                EventContext.From(EventStore, EventStoreNamespace, _eventType, EventSourceType.Default, _eventSourceId, EventStreamType.All, EventStreamId.Default, sequenceNumber, CorrelationId.NotSet),
                new ExpandoObject());
            OnEventStored(appendedEvent);
            return Task.FromResult<Result<AppendedEvent, DuplicateEventSequenceNumber>>(appendedEvent);
        });

    /// <summary>
    /// Registers the existing collaborators in a fresh test silo for activation lifecycle specifications.
    /// </summary>
    protected void ConfigureSilo()
    {
        var cache = Substitute.For<IEventTypeSchemaCache>();
        cache.ReturnsForAll<ValueTask<JsonSchema>>(async call => await _schemaCache.GetProtectionSchemaFor(call.ArgAt<EventStoreName>(0), call.ArgAt<EventTypeId>(1), call.ArgAt<EventTypeGeneration>(2), call.ArgAt<JsonSchema>(3)));
        _silo.AddService(cache);
        _silo.AddService(_supervisor);
        _silo.AddService(EventTimeProvider);
        _silo.AddService(_storage);
        _silo.AddService(_reservedEventSequenceIds);
        _silo.AddService<IStorageErrorClassifier>(new Storage.InMemory.InMemoryStorageErrorClassifier());
        _silo.AddService(_constraintValidationFactory);
        _silo.AddService(_eventTypeMigrations);
        _silo.AddService(_patternCapture);
        _silo.AddService(_complianceManager);
        _silo.AddService(_expandoObjectConverter);
        _silo.AddService(Substitute.For<IEventSerializer>());
        _silo.AddService(_eventHashCalculator);
        _silo.AddService<IOptions<ChronicleOptions>>(Options.Create(new ChronicleOptions
        {
            Telemetry = Telemetry,
            Events = new Configuration.Events
            {
                StatePersistenceInterval = StatePersistenceInterval,
                ConstraintsVersionCheckInterval = ConstraintsVersionCheckInterval,
                CausationPropertyRetention = CausationPropertyRetention
            },
            ConstraintIndexRepair = ConstraintIndexRepairConfiguration,
            Features = FeaturesConfiguration
        }));
        _silo.AddService(_eventSequenceLogger);
        _silo.AddService(NullLogger<ConstraintIndexReplay>.Instance);
        _silo.AddKeyedService<IMeter<EventSequence>>(WellKnown.MeterName, Substitute.For<IMeter<EventSequence>>());
        _silo.AddKeyedService<IActivitySource<EventSequence>>(WellKnown.MeterName, new ActivitySource<EventSequence>());
        _silo.AddProbe(_ => _namespaces);
        _silo.AddProbe(_ => _appendedEventsQueues);
        _silo.AddProbe(_ => _constraintsGrain);
        _silo.AddProbe(_ => _jobsManager);
    }

    /// <summary>
    /// Records an event accepted by the storage substitute when a spec needs to read it back.
    /// </summary>
    /// <param name="appendedEvent">The event accepted by storage.</param>
    protected virtual void OnEventStored(AppendedEvent appendedEvent)
    {
    }

    /// <summary>
    /// Configures the sequence name before grain activation.
    /// </summary>
    protected virtual void ConfigureSequenceName()
    {
    }

    /// <summary>
    /// Creates the grain under test. Overridable so a spec can substitute a variant of <see cref="EventSequence"/>
    /// whose infrastructure misbehaves in a way the substituted collaborators cannot express.
    /// </summary>
    /// <returns>The <see cref="EventSequence"/> to exercise.</returns>
    protected virtual async Task<EventSequence> CreateEventSequence()
    {
        _reservedEventSequenceIds.WellKnownDestinationOf(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceId>()).Returns(Task.FromResult<EventSequenceId?>(null));
        ConfigureSequenceName();
        return await _silo.CreateGrainAsync<EventSequence>(_eventSequenceKey.ToString());
    }

    /// <summary>
    /// Append a single event with no concurrency scope, tags or causation.
    /// </summary>
    /// <param name="occurred">An optional explicit occurrence time.</param>
    /// <returns>The <see cref="AppendResult"/> of the append.</returns>
    protected Task<AppendResult> AppendAnEvent(DateTimeOffset? occurred = null) => _eventSequence.Append(
        EventSourceType.Default,
        _eventSourceId,
        EventStreamType.All,
        EventStreamId.Default,
        _eventType,
        new JsonObject(),
        CorrelationId.New(),
        [],
        Identity.System,
        [],
        Concepts.EventSequences.Concurrency.ConcurrencyScope.None,
        occurred);

    /// <summary>
    /// Build a single already validated and compliant event ready to be appended to storage, bypassing the
    /// schema/compliance/constraint pipeline so specs can exercise the batch append and sequence-number logic directly.
    /// </summary>
    /// <returns>A validated event tuple in the shape expected by <see cref="EventSequence.AppendManyToStorage"/>.</returns>
    protected static (EventToAppend Event, ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintContext) ValidatedEvent()
    {
        var eventSourceId = EventSourceId.New();
        var eventType = new EventType("BatchEvent", EventTypeGeneration.First);
        var content = new ExpandoObject();
        var eventToAppend = new EventToAppend(
            EventSourceType.Default,
            eventSourceId,
            EventStreamType.All,
            new EventStreamId(EventStreamId.Default),
            eventType,
            [],
            new JsonObject());
        var constraintContext = new ConstraintValidationContext([], eventSourceId, eventType.Id, content);
        return (eventToAppend, content, new JsonObject(), constraintContext);
    }
}
