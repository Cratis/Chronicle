// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_json_values_with_json_text : Specification
{
    const string Stored = """{"a":1,"b":2}""";
    bool _objectJsonValueMatches;
    bool _expandoObjectMatches;
    (bool Matches, Exception? Error)[] _unserializableObjectResults;
    (bool Matches, Exception? Error)[] _unserializableNumberResults;

    void Because()
    {
        _objectJsonValueMatches = KeyValueEquality.AreEqual(JsonValue.Create(new { b = 2, a = 1 }), Stored);
        _expandoObjectMatches = KeyValueEquality.AreEqual(new { b = 2, a = 1 }.AsExpandoObject(), Stored);
        _unserializableObjectResults = Compare(JsonValue.Create(new { n = double.NaN })!, """{"n":"NaN"}""", "NaN", double.NaN);
        _unserializableNumberResults = Compare(JsonValue.Create(double.NaN), "NaN", double.NaN, """{"n":1}""");
    }

    [Fact] void should_match_an_object_json_value_to_its_json_text() => _objectJsonValueMatches.ShouldBeTrue();
    [Fact] void should_match_an_expando_object_to_its_json_text() => _expandoObjectMatches.ShouldBeTrue();
    [Fact] void should_not_throw_for_an_unserializable_json_object_value() => _unserializableObjectResults.ShouldEachConformTo(result => result.Error is null);
    [Fact] void should_not_match_an_unserializable_json_object_value() => _unserializableObjectResults.ShouldEachConformTo(result => !result.Matches);
    [Fact] void should_not_throw_for_an_unserializable_json_number_value() => _unserializableNumberResults.ShouldEachConformTo(result => result.Error is null);
    [Fact] void should_not_match_an_unserializable_json_number_value() => _unserializableNumberResults.ShouldEachConformTo(result => !result.Matches);

    static (bool Matches, Exception? Error)[] Compare(JsonValue value, params object[] lookups) => lookups
        .SelectMany(lookup => new[] { ComparePair(value, lookup), ComparePair(lookup, value) })
        .ToArray();

    static (bool Matches, Exception? Error) ComparePair(object stored, object lookup)
    {
        var matches = false;
        var error = Catch.Exception(() => matches = KeyValueEquality.AreEqual(stored, lookup));
        return (matches, error);
    }
}
