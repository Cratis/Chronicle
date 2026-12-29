// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_child_event_has_an_unusable_temporal_key : given.a_keyed_projection_pipeline
{
    [Theory]
    [InlineData("parent", "not-a-date")]
    [InlineData("parent", "")]
    [InlineData("child", "not-a-date")]
    [InlineData("child", "")]
    async Task should_not_put_a_child_under_any_parent(string unusableKey, string input)
    {
        var properties = _readModel.Schemas[ReadModelGeneration.First].Properties;
        properties["id"].Format = "date";
        var childId = properties["notes"].Item!.Properties["id"];
        childId.Type = JsonObjectType.String;
        childId.Format = "date";
        _definition = _definition.WithoutFrom().WithChild("notes", child => child.WithFrom(
            _childUpdated, new(new Dictionary<PropertyPath, string>(), "noteId", "parentId")));
        await Start();
        var otherDate = new DateOnly(2026, 12, 29);
        AddParent(DateOnly.MinValue);
        AddParent(otherDate);

        var result = await _pipeline.Handle(Event(
            _childUpdated,
            31,
            "unrelated-source",
            ("parentId", unusableKey == "parent" ? input : otherDate),
            ("noteId", unusableKey == "child" ? input : otherDate),
            ("value", "not written")));

        result.IsUnresolvable.ShouldBeTrue();
        result.FailedPartitions.ShouldBeEmpty();
        _sink.Collection.Keys.ShouldContainOnly(DateOnly.MinValue, otherDate);
        foreach (var row in _sink.Collection.Values)
        {
            ((IEnumerable<ExpandoObject>)((IDictionary<string, object?>)row)["notes"]!).ShouldBeEmpty();
        }
    }

    void AddParent(DateOnly id)
    {
        var row = new ExpandoObject();
        var values = (IDictionary<string, object?>)row;
        values["id"] = id;
        values["notes"] = Array.Empty<ExpandoObject>();
        _sink.Collection[id] = row;
    }
}
