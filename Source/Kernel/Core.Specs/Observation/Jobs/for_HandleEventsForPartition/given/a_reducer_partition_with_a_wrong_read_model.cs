// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Sinks;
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
    static readonly EventType _eventType = new("some-event", EventTypeGeneration.First);

    /// <summary>
    /// What the stored read model held each time the reducer was called.
    /// </summary>
    protected readonly List<long?> _storedCountsWhileReducing = [];
    protected Catch<JobStepResult> _result;
    protected EventSequenceNumber _failsAt = EventSequenceNumber.Unavailable;
    protected int _eventsPerBatch = 1000;
    protected EventSequenceNumber[] _events = [1UL, 2UL];
    TestKitSilo _subscriberSilo;
    InMemorySink _sink;

    protected long? StoredCount => _sink.Collection.TryGetValue(Partition, out var state) ? CountOf(state) : null;

    async Task Establish()
    {
        var readModel = new ReadModelDefinition(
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
        _sink = new InMemorySink(readModel, new TypeFormats());
        await _sink.ReplaceIsolated(Partition, StateWith(WrongCount), last_event_in_the_read_model);

        var subscriber = await CreateSubscriber(readModel);
        UseEventLog();

        _performState.EventTypes = [_eventType];
        _performState.EventObservationState = EventObservationState.Replay;
        _performState.ReplayEpoch = new(Guid.NewGuid());
        var subscription = new ObserverSubscription(
            "observer-id",
            _performState.ObserverKey,
            EventTypeSet.From(_performState.EventTypes),
            typeof(IReducerObserverSubscriber),
            SiloAddress.Zero)
        {
            Targets = [new(SiloAddress.Zero, new ConnectedClient { ConnectionId = "A" })]
        };
        _observer.GetSubscription().Returns(subscription);
        _jobStep.SetupForTesting(_observer, subscriber, Partition, subscription);
    }

    protected async Task Perform() => _result = await _jobStep.InvokePerformStep(_performState);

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

    async Task<ReducerObserverSubscriber> CreateSubscriber(ReadModelDefinition readModel)
    {
        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(call => Task.FromResult((ExpandoObject)call[4]));
        compliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(call => Task.FromResult((ExpandoObject)call[3]));
        var pipeline = new ReducerPipeline(readModel, _sink, new ObjectComparer(), compliance, "event-store", "event-store-namespace", () => Task.CompletedTask);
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

    void UseEventLog() =>
        _storage.GetEventStore("event-store").GetNamespace("event-store-namespace").GetEventSequence(EventSequenceId.Log)
            .GetRange(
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
