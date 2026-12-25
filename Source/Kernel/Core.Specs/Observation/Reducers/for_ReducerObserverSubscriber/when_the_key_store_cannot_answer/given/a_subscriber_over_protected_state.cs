// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using NSubstitute.ClearExtensions;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_key_store_cannot_answer.given;

/// <summary>
/// A subscriber over a real pipeline and sink. The sink holds a state protected with real keys, and the client only changes
/// the unprotected status of the state it is given.
/// </summary>
public class a_subscriber_over_protected_state : for_ReducerObserverSubscriber.given.a_subscriber_with_a_cached_pipeline
{
    protected const string Partition = ProtectedReadModelState.Partition;
    protected readonly ProtectedReadModelState _protected = new();
    protected readonly List<ReduceOperation> _operations = [];
    protected Action _whenTheClientReduces = () => { };
    protected Exception? _clientFailure;
    protected InMemorySink _sink;
    protected string _storedBefore;

    async Task Establish()
    {
        await _protected.InitializeAsync();
        var definition = new ReadModelDefinition(
            "person",
            "People",
            "Person",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            "person-reducer",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { { (ReadModelGeneration)1, _protected.Schema } },
            []);
        _sink = new InMemorySink(definition, new TypeFormats());
        _sink.Collection[Partition] = _protected.Stored;
        _storedBefore = StoredFor(Partition);

        var pipeline = new ReducerPipeline(definition, _sink, new ObjectComparer(), _protected.Compliance, "store", "Default", () => Task.CompletedTask);
        _firstPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>())
            .Returns(call => pipeline.Reduce(call.Arg<ReducerContext>(), call.Arg<ReducerDelegate>(), call.Arg<bool>()));
        _firstPipeline.ReducePage(Arg.Any<IReadOnlyList<ReducerContext>>(), Arg.Any<ReducerPageDelegate>(), Arg.Any<bool>())
            .Returns(call => pipeline.ReducePage(call.Arg<IReadOnlyList<ReducerContext>>(), call.Arg<ReducerPageDelegate>(), call.Arg<bool>()));

        _mediator.ClearSubstitute();
        _mediator.When(_ => _.OnNext(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReduceOperation>(), Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call => ReduceInTheClient(call.Arg<ReduceOperation>(), call.Arg<TaskCompletionSource<ReducerSubscriberResult>>()));
        _mediator.When(_ => _.OnNextPage(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<IReadOnlyList<ReduceOperation>>(), Arg.Any<IReadOnlyDictionary<Key, TaskCompletionSource<ReducerSubscriberResult>>>()))
            .Do(call =>
            {
                var completions = call.Arg<IReadOnlyDictionary<Key, TaskCompletionSource<ReducerSubscriberResult>>>();
                foreach (var operation in call.Arg<IReadOnlyList<ReduceOperation>>())
                {
                    ReduceInTheClient(operation, completions[operation.Partition]);
                }
            });
    }

    protected static ExpandoObject NewValues() => ProtectedReadModelState.Values("grace@example.com", "new-subject-secret", "new-global-secret");

    protected static ExpandoObject Suspended(ExpandoObject state)
    {
        var suspended = new ExpandoObject();
        var properties = (IDictionary<string, object?>)suspended;
        foreach (var (name, value) in state)
        {
            properties[name] = value;
        }

        properties["status"] = "suspended";
        return suspended;
    }

    protected static AppendedEvent CreateEvent(string partition, ulong sequenceNumber) =>
        new(
            EventContext.From(
                "store",
                "Default",
                EventType.Unknown,
                EventSourceType.Default,
                partition,
                EventStreamType.All,
                EventStreamId.Default,
                sequenceNumber,
                CorrelationId.NotSet),
            new ExpandoObject());

    protected static ObserverSubscriberContext Context() => new(new ConnectedClient { ConnectionId = "connection" });

    protected Task<ObserverSubscriberResult> Deliver() => _subscriber.OnNext(Partition, [CreateEvent(Partition, 5UL)], Context());

    protected string StoredFor(string partition) => _protected.AsJson(_sink.Collection[partition]);

    void ReduceInTheClient(ReduceOperation operation, TaskCompletionSource<ReducerSubscriberResult> completion)
    {
        _operations.Add(operation);
        _whenTheClientReduces();
        if (_clientFailure is not null)
        {
            completion.SetException(_clientFailure);
            return;
        }

        completion.SetResult(new(
            ObserverSubscriberResult.Ok(operation.Events.Last().Context.SequenceNumber),
            Suspended(operation.InitialState ?? NewValues())));
    }
}
