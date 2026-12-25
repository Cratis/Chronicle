// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Branches;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_in_a_rehearsal.given;

/// <summary>
/// Main counts two visits for the account <c language="text">first</c>, written at <see cref="CountedAt"/>. The rehearsal
/// Staging reduces into an overlay over main's read model and has nothing of its own yet.
/// </summary>
public class a_pipeline_over_an_overlay : Specification
{
    protected const ulong CountedAt = 10UL;
    protected static readonly Key _key = new("first", Properties.ArrayIndexers.NoIndexers);
    protected InMemorySink _main;
    protected InMemorySink _rehearsal;
    protected OverlaySink _overlay;
    protected ReducerPipeline _pipeline;

    async Task Establish()
    {
        var readModel = ReadModel();
        _main = new InMemorySink(readModel, new TypeFormats());
        _rehearsal = new InMemorySink(readModel, new TypeFormats());
        _overlay = new(_rehearsal, _main, new(new BranchTombstoneStorage(), BranchSuffix.For(new RehearsalName("Staging")), readModel.ContainerName));

        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult((ExpandoObject)callInfo[4]));
        compliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult((ExpandoObject)callInfo[3]));
        compliance.ReleaseForUpdate(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult((ExpandoObject)callInfo[3]));
        _pipeline = new ReducerPipeline(readModel, _overlay, new ObjectComparer(), compliance, "store", "tenant-a~staging", () => Task.CompletedTask);

        var counted = new ExpandoObject();
        ((IDictionary<string, object?>)counted)["Visits"] = 2L;
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), Event(CountedAt), new ExpandoObject());
        changeset.ReplaceState(counted, [new PropertyDifference(new Properties.PropertyPath("Visits"), null, 2L)]);
        await _main.ApplyChanges(_key, changeset, CountedAt);
    }

    protected static long VisitsIn(IDictionary<string, object?>? instance) => Convert.ToInt64(instance!["Visits"]);

    protected static ReducerContext Context(ulong sequenceNumber) => new([Event(sequenceNumber)], _key);

    protected static Task<ReducerSubscriberResult> CountVisit(IEnumerable<AppendedEvent> events, ExpandoObject? initial)
    {
        var visits = initial is not null && ((IDictionary<string, object?>)initial).TryGetValue("Visits", out var existing) && existing is not null ? Convert.ToInt64(existing) : 0;
        var next = new ExpandoObject();
        ((IDictionary<string, object?>)next)["Visits"] = visits + 1;
        return Task.FromResult(new ReducerSubscriberResult(
            new ObserverSubscriberResult(ObserverSubscriberState.Ok, events.Last().Context.SequenceNumber, [], string.Empty),
            next));
    }

    void Destroy()
    {
        _main.Dispose();
        _rehearsal.Dispose();
    }

    static AppendedEvent Event(ulong sequenceNumber) => new(
        EventContext.From("store", "tenant-a", new("Visited", EventTypeGeneration.First), EventSourceType.Default, "first", EventStreamType.All, EventStreamId.Default, sequenceNumber, CorrelationId.New(), null, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
        new ExpandoObject());

    static ReadModelDefinition ReadModel() => new(
        "visits",
        "visits",
        "Visits",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Reducer,
        "visits-reducer",
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
        []);
}
