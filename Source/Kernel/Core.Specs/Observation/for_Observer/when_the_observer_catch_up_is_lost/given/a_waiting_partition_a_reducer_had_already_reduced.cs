// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost.given;

/// <summary>
/// The catch-up reduced and stored the waiting event before it was lost, and the partition has one more event after it.
/// </summary>
public class a_waiting_partition_a_reducer_had_already_reduced : a_reducer_partition_waiting_for_the_observer_catch_up
{
    /// <summary>
    /// Only two distinct events exist. Counting the reduced one again is the existing limit tracked in #4254, not a desired result.
    /// </summary>
    protected const long CountWithTheReducedEventCountedAgain = 3;
    protected static readonly EventSequenceNumber _nextEvent = 21UL;
    protected AppendedEvent[] _batch = [];
    protected long _countBeforeTheLoss;
    protected long _countAfterTheCatchUp;
    static readonly AppendedEvent[] _eventsOfThePartition = [EventAt(_waitingEvent), EventAt(_nextEvent)];
    ReadModelDefinition _definition;
    IReadModelsCompliance _compliance;
    InMemorySink _readModels;

    protected override bool CursorHasMoved => false;

    protected IEnumerable<TRequest> Started<TRequest>() => _jobsManager.ReceivedCalls()
        .SelectMany(_ => _.GetArguments())
        .OfType<TRequest>();

    async Task Establish()
    {
        _definition = new ReadModelDefinition(
            "counter",
            "Counters",
            "Counter",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            "counter-reducer",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { { (ReadModelGeneration)1, new JsonSchema() } },
            []);

        _compliance = Substitute.For<IReadModelsCompliance>();
        _compliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult((ExpandoObject)callInfo[4]));
        _compliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult((ExpandoObject)callInfo[3]));

        _readModels = new InMemorySink(_definition, new TypeFormats());
        _sink = _readModels;

        await Reduce([EventAt(_waitingEvent)]);
        _countBeforeTheLoss = StoredCount();
    }

    /// <summary>
    /// Reduces what a catch-up of the partition reads when it starts from the given position.
    /// </summary>
    /// <param name="start">The position the started catch-up was requested from.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task CatchUpThePartitionFrom(EventSequenceNumber start)
    {
        _batch = [.. _eventsOfThePartition.Where(_ => _.Context.SequenceNumber >= start)];
        await Reduce(_batch);
        _countAfterTheCatchUp = StoredCount();
    }

    /// <summary>
    /// Reduces what a replay of the partition reads, starting from nothing and replacing the stored read model.
    /// </summary>
    /// <param name="start">The position the started replay was requested from.</param>
    /// <returns>Awaitable task.</returns>
    protected Task ReplayThePartitionFrom(EventSequenceNumber start)
    {
        _readModels = new InMemorySink(_definition, new TypeFormats());
        return CatchUpThePartitionFrom(start);
    }

    static AppendedEvent EventAt(EventSequenceNumber sequenceNumber) =>
        new(EventContext.EmptyWithEventSourceId(_waitingPartition) with { EventType = event_type, SequenceNumber = sequenceNumber }, new ExpandoObject());

    static Task<ReducerSubscriberResult> CountEvents(IEnumerable<AppendedEvent> events, ExpandoObject? initial)
    {
        var count = initial is not null && ((IDictionary<string, object?>)initial).TryGetValue("count", out var value) ? Convert.ToInt64(value) : 0L;
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = count + events.Count();
        return Task.FromResult(new ReducerSubscriberResult(ObserverSubscriberResult.Ok(events.Last().Context.SequenceNumber), state));
    }

    Task Reduce(AppendedEvent[] events) =>
        new ReducerPipeline(_definition, _readModels, new ObjectComparer(), _compliance, "store", "namespace", () => Task.CompletedTask)
            .Reduce(new ReducerContext(events, _waitingPartition), CountEvents, createNotification: false);

    long StoredCount() => Convert.ToInt64(((IDictionary<string, object?>)_readModels.Collection[_waitingPartition.Value])["count"]);
}
