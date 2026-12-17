// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_ChildKeyComparison;

public class when_comparing_wrapped_identities_against_json_text : Specification
{
    const string Stored = """{"a":1,"b":2}""";
    const string Equivalent = """{"b":2,"a":1}""";
    bool _nestedConceptRemoval;
    bool _nestedConceptIdentifier;
    bool _nestedConceptSameText;
    bool _objectJsonValue;
    bool _stringJsonValue;
    Exception _unclassifiableError;
    bool _unclassifiable;
    bool _objectJsonValueScans;

    void Because()
    {
        var nested = new wrapped_id(new string_id(Equivalent));
        _nestedConceptRemoval = ChildRemovalMatching.Matches(Stored, nested, nested.ToString());
        _nestedConceptIdentifier = ChildIdentifier.For(new PropertyPath("id"), nested).Matches(Stored, true);
        _nestedConceptSameText = ChildIdentifier.For(new PropertyPath("id"), new wrapped_id(new string_id(Stored))).Matches(Stored, true);
        _objectJsonValue = ChildIdentifier.For(new PropertyPath("id"), JsonValue.Create(new { b = 2, a = 1 })).Matches(Stored, true);
        _stringJsonValue = JsonColumnSearch.CompareLoose(Stored, JsonValue.Create(Equivalent));
        _unclassifiableError = Catch.Exception(() => _unclassifiable = JsonColumnSearch.CompareLoose(null, JsonValue.Create(new { n = double.NaN })));
        _objectJsonValueScans = ChildKeyComparison.RequiresJsonScan(JsonValue.Create(new { b = "two", a = "one" }));
    }

    [Fact] void should_not_remove_a_sibling_through_a_nested_string_concept() => _nestedConceptRemoval.ShouldBeFalse();
    [Fact] void should_not_match_a_sibling_through_a_nested_string_concept() => _nestedConceptIdentifier.ShouldBeFalse();
    [Fact] void should_match_the_same_text_through_a_nested_string_concept() => _nestedConceptSameText.ShouldBeTrue();
    [Fact] void should_match_an_object_json_value_against_its_json_text() => _objectJsonValue.ShouldBeTrue();
    [Fact] void should_not_match_a_string_json_value_holding_equivalent_json_text() => _stringJsonValue.ShouldBeFalse();

    [Fact] void should_not_throw_for_an_unclassifiable_json_value() => _unclassifiableError.ShouldBeNull();
    [Fact] void should_not_match_an_unclassifiable_json_value() => _unclassifiable.ShouldBeFalse();
    [Fact] void should_not_narrow_sql_candidates_for_an_object_json_value() => _objectJsonValueScans.ShouldBeTrue();

    record string_id(string Value) : ConceptAs<string>(Value);
    record wrapped_id(string_id Value) : ConceptAs<string_id>(Value);
}
