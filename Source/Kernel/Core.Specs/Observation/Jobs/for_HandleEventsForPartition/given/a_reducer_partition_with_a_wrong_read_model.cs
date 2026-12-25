// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.given;

/// <summary>
/// A replay step over a real reducer subscriber, pipeline and in-memory sink. The read model holds a wrong count of 99 at event 2.
/// </summary>
public class a_reducer_partition_with_a_wrong_read_model : a_performing_job_step
{
    protected const string Partition = "some-partition";
    protected const long WrongCount = 99;
    protected static readonly EventSequenceNumber last_event_in_the_read_model = 2UL;
    protected static readonly EventType _eventType = new("some-event", EventTypeGeneration.First);

    /// <summary>
    /// What the stored read model held each time the reducer was called.
    /// </summary>
    protected readonly List<long?> _storedCountsWhileReducing = [];
    protected Catch<JobStepResult> _result;
    protected EventSequenceNumber _failsAt = EventSequenceNumber.Unavailable;

    /// <summary>
    /// The count at which the key store cannot answer when the new state is to be protected.
    /// </summary>
    protected long? _keyStoreFailsAtCount;
    protected int _eventsPerBatch = 1000;
    protected EventSequenceNumber[] _events = [1UL, 2UL];

    /// <summary>
    /// The definition stored for the reducer.
    /// </summary>
    protected ReducerDefinition _reducer = new("observer-id", EventSequenceId.Log, [new EventTypeWithKeyExpression(_eventType, "$eventSourceId")], "counter", true, []);
    protected ReducerDefinition[] _otherReducers = [];
    protected ProjectionDefinition[] _projections = [];

    /// <summary>
    /// The sink the step finds for the read model, when it is not the one the reducer writes to.
    /// </summary>
    protected ISink? _sinkOfTheStep;

    /// <summary>
    /// Decides which deliveries, counted from 1, reach an activation that holds no rebuild. The commit is a delivery too.
    /// </summary>
    protected Func<int, bool> _reachesNewActivation = _ => false;

    /// <summary>
    /// Decides which deliveries, counted from 1, reach a silo that does not know about rebuilding.
    /// </summary>
    protected Func<int, bool> _reachesOlderSilo = _ => false;
    protected InMemorySink _sink;
    ReadModelDefinition _readModel;
    ObserverSubscription _subscription;
    IReducerObserverSubscriber _activation;
    TestKitSilo _subscriberSilo;
    int _deliveries;

    protected long? StoredCount => _sink.Collection.TryGetValue(Partition, out var state) ? CountOf(state) : null;

    async Task Establish()
    {
        _readModel = new ReadModelDefinition(
            "counter",
            "Counters",
            "Counter",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            "observer-id",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { { (ReadModelGeneration)1, new JsonSchema() } },
            []);
        _sink = new InMemorySink(_readModel, new TypeFormats());
        await _sink.ReplaceIsolated(Partition, StateWith(WrongCount), last_event_in_the_read_model);

        UseEventLog();
        UseDefinitions();
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));
        _observer.GetState().Returns(new ObserverState());
        _silo.AddProbe(_ => Substitute.For<IProjectionChangesetNotifier>());

        _performState.EventTypes = [_eventType];
        _performState.EventObservationState = EventObservationState.Replay;
        _performState.ReplayEpoch = new(Guid.NewGuid());
        _performState.RebuildsReadModel = true;
        _subscription = new ObserverSubscription(
            "observer-id",
            _performState.ObserverKey,
            EventTypeSet.From(_performState.EventTypes),
            typeof(IReducerObserverSubscriber),
            SiloAddress.Zero)
        {
            Targets = [new(SiloAddress.Zero, new ConnectedClient { ConnectionId = "A" })]
        };
        _observer.GetSubscription().Returns(_subscription);
        await UseNewActivation();
    }

    protected async Task Perform() => _result = await _jobStep.InvokePerformStep(_performState);

    protected async Task UseNewActivation()
    {
        _activation = await CreateSubscriber();
        _jobStep.SetupForTesting(_observer, CreateRoute(), Partition, _subscription);
    }

    protected Task StoreAt(EventSequenceNumber position) => _sink.ReplaceIsolated(Partition, StateWith(WrongCount), position);

    protected int CountWarningsThatTheReadModelWasNotCorrected() => WarningCapture.Warnings.Count(_ => _.Event.Name == "ReadModelNotCorrected");

    /// <summary>
    /// Checks that the partition failed at its first event, and that the retry still knows it retries a replay of every event. Only such a retry rebuilds.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected Task ReportedFailureAtTheStart() => _observer.Received(1).PartitionFailed(
        Arg.Any<Key>(),
        EventSequenceNumber.First,
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        Arg.Any<FailureKind>(),
        Arg.Any<FailedPartitionId?>(),
        Arg.Any<Guid?>(),
        Arg.Is<PartitionFailureContext>(context => context.ReplayEpoch == _performState.ReplayEpoch && context.ReplayUpTo == null));

    protected Task ReportedNoFailure() => _observer.DidNotReceive().PartitionFailed(
        Arg.Any<Key>(),
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        Arg.Any<FailureKind>(),
        Arg.Any<FailedPartitionId?>(),
        Arg.Any<Guid?>(),
        Arg.Any<PartitionFailureContext>());

    static ExpandoObject StateWith(long count)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = count;
        return state;
    }

    static long CountOf(ExpandoObject? state) =>
        state is not null && ((IDictionary<string, object?>)state).TryGetValue("count", out var value) ? Convert.ToInt64(value) : 0L;

    static AppendedEvent CreateEvent(EventSequenceNumber sequenceNumber) =>
        AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_eventType, sequenceNumber);

    IReducerObserverSubscriber CreateRoute()
    {
        var route = Substitute.For<IReducerObserverSubscriber>();
        route.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => Deliver(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<ObserverSubscriberContext>()));
        return route;
    }

    async Task<ObserverSubscriberResult> Deliver(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
    {
        var delivery = ++_deliveries;
        if (_reachesNewActivation(delivery)) _activation = await CreateSubscriber();
        return await _activation.OnNext(partition, events, _reachesOlderSilo(delivery) ? context with { Rebuild = null } : context);
    }

    async Task<ReducerObserverSubscriber> CreateSubscriber()
    {
        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(call => CountOf((ExpandoObject)call[4]) == _keyStoreFailsAtCount
                ? Task.FromException<ExpandoObject>(new EncryptionKeyStoreNotResponding("some-subject", new TimeoutException()))
                : Task.FromResult((ExpandoObject)call[4]));
        compliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(call => Task.FromResult((ExpandoObject)call[3]));
        compliance.ReleaseForUpdate(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(call => Task.FromResult((ExpandoObject)call[3]));
        var pipeline = new ReducerPipeline(_readModel, _sink, new ObjectComparer(), compliance, "event-store", "event-store-namespace", () => Task.CompletedTask);
        var pipelines = Substitute.For<IReducerPipelineFactory>();
        pipelines.Create(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReducerDefinition>()).Returns(pipeline);

        var notifier = Substitute.For<IProjectionChangesetNotifier>();
        var definition = Substitute.For<IStorage<ReducerDefinition>>();
        definition.State = new ReducerDefinition("observer-id", EventSequenceId.Log, [], "counter", true, []);
        _subscriberSilo = new TestKitSilo();
        _subscriberSilo.AddProbe(_ => notifier);
        _subscriberSilo.Options.StorageFactory = _ => definition;
        _subscriberSilo.AddService(pipelines);
        _subscriberSilo.AddService(CreateReducer());
        _subscriberSilo.AddService(_configurationProvider);
        _subscriberSilo.AddService<TimeProvider>(TimeProvider.System);
        _subscriberSilo.AddService(Substitute.For<ILogger<ReducerObserverSubscriber>>());

        var key = new ObserverSubscriberKey("observer-id", "event-store", "event-store-namespace", EventSequenceId.Log, Partition, string.Empty);
        return await _subscriberSilo.CreateGrainAsync<ReducerObserverSubscriber>(key.ToString());
    }

    IReducerMediator CreateReducer()
    {
        var mediator = Substitute.For<IReducerMediator>();
        mediator.When(_ => _.OnNext(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReduceOperation>(), Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call =>
            {
                _storedCountsWhileReducing.Add(StoredCount);
                var operation = call.Arg<ReduceOperation>();
                var events = operation.Events.ToArray();
                var failed = events.Any(@event => @event.Context.SequenceNumber == _failsAt);
                call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(failed
                    ? new(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The reducer failed"), null)
                    : new(ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber), StateWith(CountOf(operation.InitialState) + events.Length)));
            });
        return mediator;
    }

    void UseDefinitions()
    {
        var eventStore = _storage.GetEventStore("event-store");
        eventStore.Reducers.Get(Arg.Any<ReducerId>()).Returns(_ => _reducer);
        eventStore.Reducers.GetAll().Returns(_ => [_reducer, .. _otherReducers]);
        eventStore.Projections.GetAll().Returns(_ => _projections);
        eventStore.ReadModels.Get(Arg.Any<ReadModelIdentifier>()).Returns(_ => _readModel);
        eventStore.GetNamespace("event-store-namespace").Sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(_ => _sinkOfTheStep ?? _sink);
    }

    void UseEventLog()
    {
        var eventLog = _storage.GetEventStore("event-store").GetNamespace("event-store-namespace").GetEventSequence(EventSequenceId.Log);

        // A redacted event keeps its position, so the tail never moves back behind the read model.
        eventLog.GetTailSequenceNumber().Returns(_ => _events.Length == 0 ? last_event_in_the_read_model : _events[^1]);
        eventLog.GetRange(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId>(),
            Arg.Any<IEnumerable<EventType>>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IEventCursor>(new EventLogCursor(
                _events
                    .Where(sequenceNumber => sequenceNumber >= call.ArgAt<EventSequenceNumber>(0) && sequenceNumber <= call.ArgAt<EventSequenceNumber>(1))
                    .Select(CreateEvent)
                    .Chunk(_eventsPerBatch))));
    }

    sealed class EventLogCursor(IEnumerable<AppendedEvent[]> batches) : IEventCursor
    {
        readonly Queue<AppendedEvent[]> _batches = new(batches);

        public IEnumerable<AppendedEvent> Current { get; private set; } = [];

        public Task<bool> MoveNext()
        {
            var moved = _batches.TryDequeue(out var batch);
            Current = batch ?? [];
            return Task.FromResult(moved);
        }

        public void Dispose()
        {
        }
    }
}
