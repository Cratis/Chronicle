// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes;

public class and_a_root_join_is_on_a_time : Specification
{
    static readonly TimeOnly _joinTime = new(8, 30, 45);
    InMemorySink _sink;
    ExpandoObject? _sameTime;
    ExpandoObject? _otherSecond;

    void Establish()
    {
        var readModel = new ReadModelDefinition(
            "test",
            "test",
            "test",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                [ReadModelGeneration.First] = JsonSchema.FromType<TestReadModel>()
            },
            []);
        _sink = new InMemorySink(readModel, new TypeFormats());
        AddRow("same-time", _joinTime);
        AddRow("other-second", new TimeOnly(8, 30, 1));
    }

    async Task Because()
    {
        var initial = new ExpandoObject();
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(initial);
        changeset.Changes.Returns(
        [
            new Joined(
                initial,
                _joinTime,
                new PropertyPath("time"),
                ArrayIndexers.NoIndexers,
                [new PropertiesChanged<ExpandoObject>(initial, [new PropertyDifference(new PropertyPath("count"), 0L, 1L)])])
        ]);
        await _sink.ApplyChanges(new Key(_joinTime, ArrayIndexers.NoIndexers), changeset, EventSequenceNumber.Unavailable);
        _sameTime = await _sink.FindOrDefault(new Key("same-time", ArrayIndexers.NoIndexers));
        _otherSecond = await _sink.FindOrDefault(new Key("other-second", ArrayIndexers.NoIndexers));
    }

    [Fact] void should_update_the_row_with_the_same_time() => ((IDictionary<string, object?>)_sameTime!)["count"].ShouldEqual(1L);
    [Fact] void should_not_update_the_row_whose_time_differs_in_seconds() => ((IDictionary<string, object?>)_otherSecond!)["count"].ShouldEqual(0L);

    void AddRow(string id, TimeOnly time)
    {
        var row = new ExpandoObject();
        var fields = (IDictionary<string, object?>)row;
        fields["id"] = id;
        fields["time"] = time;
        fields["count"] = 0L;
        _sink.Collection[id] = row;
    }

    record TestReadModel(string Id, TimeOnly Time, long Count);
}
