// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

public class as_text : Specification
{
    const string Text = "23:59:59.1234567";

    static readonly TimeOnly _time = new TimeOnly(23, 59, 59).Add(TimeSpan.FromTicks(1234567));

    BsonDocument _result;
    IDictionary<string, object?> _readBack;

    void Because()
    {
        var converter = new ExpandoObjectConverter(new TypeFormats(), TimeOfDayFormat.Text);
        var schema = JsonSchema.FromType<TypeWithNestedTimes>();

        dynamic nested = new ExpandoObject();
        nested.time = _time;
        dynamic source = new ExpandoObject();
        source.time = _time;
        source.nullableTime = _time;
        source.times = new[] { _time };
        source.concept = new TimeConcept(_time);
        source.nested = nested;
        source.children = new object[] { nested };
        source.withoutSchema = _time;

        _result = converter.ToBsonDocument((ExpandoObject)source, schema);
        _readBack = converter.ToExpandoObject(_result, schema);
    }

    [Fact] void should_write_the_property_as_text() => _result["time"].ShouldEqual(new BsonString(Text));
    [Fact] void should_write_the_nullable_property_as_text() => _result["nullableTime"].ShouldEqual(new BsonString(Text));
    [Fact] void should_write_the_list_items_as_text() => _result["times"].AsBsonArray.ShouldEqual([new BsonString(Text)]);
    [Fact] void should_write_the_concept_as_text() => _result["concept"].ShouldEqual(new BsonString(Text));
    [Fact] void should_write_the_nested_time_as_text() => _result["nested"]["time"].ShouldEqual(new BsonString(Text));
    [Fact] void should_write_the_child_time_as_text() => _result["children"][0]["time"].ShouldEqual(new BsonString(Text));
    [Fact] void should_write_a_time_without_a_schema_as_text() => _result["withoutSchema"].ShouldEqual(new BsonString(Text));
    [Fact] void should_read_the_property_back() => _readBack["time"].ShouldEqual(_time);
    [Fact] void should_read_the_nullable_property_back() => _readBack["nullableTime"].ShouldEqual(_time);
    [Fact] void should_read_the_list_back() => ((IEnumerable<object>)_readBack["times"]!).ShouldEqual([_time]);
    [Fact] void should_read_the_concept_back() => _readBack["concept"].ShouldEqual(_time);
    [Fact] void should_read_the_nested_time_back() => TimeOf(_readBack["nested"]).ShouldEqual(_time);
    [Fact] void should_read_the_child_time_back() => TimeOf(((IEnumerable<object>)_readBack["children"]!).Single()).ShouldEqual(_time);
    [Fact] void should_read_a_value_without_a_schema_back_as_the_text() => _readBack["withoutSchema"].ShouldEqual(Text);

    static object? TimeOf(object? holder) => ((IDictionary<string, object?>)holder!)["time"];
}
