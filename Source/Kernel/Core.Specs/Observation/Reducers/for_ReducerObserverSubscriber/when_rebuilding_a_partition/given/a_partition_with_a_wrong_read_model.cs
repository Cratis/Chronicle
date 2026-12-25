// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition.given;

/// <summary>
/// A subscriber over a real pipeline and in-memory sink. The reducer counts events and sets a name that is encrypted when stored.
/// The read model holds a wrong count of 99 at event 2.
/// </summary>
public class a_partition_with_a_wrong_read_model : Specification
{
    protected const string Partition = "the-partition";
    protected const long WrongCount = 99;
    protected const string Name = "Jane";
    protected const string EncryptedName = $"{EncryptionPrefix}{Name}";
    protected static readonly EventSequenceNumber _bound = 10UL;
    const string EncryptionPrefix = "encrypted:";
    static readonly ReplayEpoch _epoch = new(Guid.Parse("6a1c4a44-3c5b-4e1c-8a56-0a1f1e7f8a01"));
    static readonly EventType _eventType = new("some-event", EventTypeGeneration.First);

    /// <summary>
    /// The count and name the reducer was given each time it was called.
    /// </summary>
    protected readonly List<(long Count, string? Name)> _initialStates = [];

    /// <summary>
    /// What the stored read model held each time the reducer was called.
    /// </summary>
    protected readonly List<long?> _storedCountsWhileReducing = [];
    protected ReducerObserverSubscriber _subscriber;
    protected IProjectionChangesetNotifier _notifier;
    protected InMemorySink _sink;
    protected EventSequenceNumber _failsAt = EventSequenceNumber.Unavailable;
    protected EventSequenceNumber _removesAt = EventSequenceNumber.Unavailable;

    protected long? StoredCount => _sink.Collection.TryGetValue(Partition, out var state) ? CountOf(state) : null;

    protected string? StoredName => NameOf(_sink.Collection[Partition]);

    async Task Establish()
    {
        var readModel = new ReadModelDefinition(
            "counter",
            "Counters",
            "Counter",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            "the-reducer",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { { (ReadModelGeneration)1, new JsonSchema() } },
            []);
        _sink = new InMemorySink(readModel, new TypeFormats());
        await _sink.ReplaceIsolated(Partition, StateWith(WrongCount, EncryptedName), 2UL);

        var pipeline = new ReducerPipeline(readModel, _sink, new ObjectComparer(), CreateCompliance(), "the-store", "the-namespace", () => Task.CompletedTask);
        var pipelines = Substitute.For<IReducerPipelineFactory>();
        pipelines.Create(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReducerDefinition>()).Returns(pipeline);

        _notifier = Substitute.For<IProjectionChangesetNotifier>();
        _notifier.HasSubscribers().Returns(true);
        var definition = Substitute.For<IStorage<ReducerDefinition>>();
        definition.State = new ReducerDefinition("the-reducer", EventSequenceId.Log, [], "counter", true, []);
        var configuration = Substitute.For<IConfigurationForObserverProvider>();
        configuration.GetFor(Arg.Any<string>()).Returns(new Observers());

        var silo = new TestKitSilo();
        silo.AddProbe(_ => _notifier);
        silo.Options.StorageFactory = _ => definition;
        silo.AddService(pipelines);
        silo.AddService(CreateReducer());
        silo.AddService(configuration);
        silo.AddService<TimeProvider>(TimeProvider.System);
        silo.AddService(Substitute.For<ILogger<ReducerObserverSubscriber>>());

        var key = new ObserverSubscriberKey("the-reducer", "the-store", "the-namespace", EventSequenceId.Log, Partition, string.Empty);
        _subscriber = await silo.CreateGrainAsync<ReducerObserverSubscriber>(key.ToString());
    }

    protected Task<ObserverSubscriberResult> Fold(EventSequenceNumber after, params ulong[] events) =>
        Deliver(_epoch, new PartitionRebuildDelivery(after), events);

    protected Task<ObserverSubscriberResult> FoldForAnotherReplay(EventSequenceNumber after, params ulong[] events) =>
        Deliver(new ReplayEpoch(Guid.NewGuid()), new PartitionRebuildDelivery(after), events);

    protected Task<ObserverSubscriberResult> Commit(ulong lastEvent, EventSequenceNumber bound) =>
        Deliver(_epoch, new PartitionRebuildDelivery(lastEvent) { CommitAt = bound }, lastEvent);

    protected Task<ObserverSubscriberResult> DeliverWithoutRebuild(params ulong[] events) => Deliver(_epoch, null, events);

    protected Task Notified(int times) =>
        _notifier.Received(times).Notify(Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReadModelKey>(), Arg.Any<JsonObject>(), Arg.Any<ReadModelChangeContext>());

    protected Task NotifiedOnceAbout(ReadModelChangeType changeType) =>
        _notifier.Received(1).Notify(
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<ReadModelKey>(),
            Arg.Any<JsonObject>(),
            Arg.Is<ReadModelChangeContext>(change => change.ChangeType == changeType));

    static ExpandoObject StateWith(long count, string? name)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = count;
        ((IDictionary<string, object?>)state)["name"] = name;
        return state;
    }

    static long CountOf(ExpandoObject? state) =>
        state is not null && ((IDictionary<string, object?>)state).TryGetValue("count", out var value) ? Convert.ToInt64(value) : 0L;

    static string? NameOf(ExpandoObject? state) =>
        state is not null && ((IDictionary<string, object?>)state).TryGetValue("name", out var value) ? value?.ToString() : null;

    static IReadModelsCompliance CreateCompliance()
    {
        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(call => Task.FromResult(StateWith(CountOf((ExpandoObject)call[4]), $"{EncryptionPrefix}{NameOf((ExpandoObject)call[4])}")));
        compliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(call => Task.FromResult(StateWith(CountOf((ExpandoObject)call[3]), NameOf((ExpandoObject)call[3])?[EncryptionPrefix.Length..])));
        compliance.ReleaseForUpdate(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(call => Task.FromResult(StateWith(CountOf((ExpandoObject)call[3]), NameOf((ExpandoObject)call[3])?[EncryptionPrefix.Length..])));
        return compliance;
    }

    Task<ObserverSubscriberResult> Deliver(ReplayEpoch epoch, PartitionRebuildDelivery? rebuild, params ulong[] events) =>
        _subscriber.OnNext(
            Partition,
            events.Select(sequenceNumber => AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_eventType, sequenceNumber)).ToArray(),
            new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" }) { Origin = ObservationOrigin.Replay, ReplayEpoch = epoch, Rebuild = rebuild });

    IReducerMediator CreateReducer()
    {
        var mediator = Substitute.For<IReducerMediator>();
        mediator.When(_ => _.OnNext(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReduceOperation>(), Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call =>
            {
                var operation = call.Arg<ReduceOperation>();
                var events = operation.Events.Select(@event => @event.Context.SequenceNumber).ToArray();
                _storedCountsWhileReducing.Add(StoredCount);
                _initialStates.Add((CountOf(operation.InitialState), NameOf(operation.InitialState)));
                call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(events.Contains(_failsAt)
                    ? new(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The reducer failed"), null)
                    : new(ObserverSubscriberResult.Ok(events[^1]), events.Contains(_removesAt) ? null : StateWith(CountOf(operation.InitialState) + events.Length, Name)));
            });
        return mediator;
    }
}
