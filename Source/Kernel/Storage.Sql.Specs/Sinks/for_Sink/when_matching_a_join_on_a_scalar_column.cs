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
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink;

public class when_matching_a_join_on_a_scalar_column : Specification
{
    SqlSinkHarness _harness;
    ISink _sink;
    bool _matched;
    bool _unknownMatched;

    async Task Establish()
    {
        _harness = new SqlSinkHarness();
        var schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"id":{"type":"string"},"linkId":{"type":"string"}}}""");
        _sink = _harness.CreateSink(new ReadModelDefinition("joined", "joined_rows", "Joined", ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Projection, "joined", SinkDefinition.None, new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }, []));
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("linkId", null, "link-1")])]);
        await _sink.ApplyChanges(new Key("root", ArrayIndexers.NoIndexers), changeset, 1UL);
    }

    async Task Because()
    {
        _matched = await _sink.HasJoinMatch(new PropertyPath("linkId"), "link-1");
        _unknownMatched = await _sink.HasJoinMatch(new PropertyPath("linkId"), "link-2");
    }

    void Destroy() => _harness.Dispose();

    [Fact] void should_match_a_row_holding_the_value_in_a_scalar_column() => _matched.ShouldBeTrue();
    [Fact] void should_not_match_a_value_no_row_holds() => _unknownMatched.ShouldBeFalse();
}
