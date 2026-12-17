// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_strings_holding_json_text : Specification
{
    const string Stored = """{"a":1,"b":2}""";
    const string Equivalent = """{"b":2,"a":1}""";
    bool[] _nonMatches;
    bool[] _matches;

    void Because()
    {
        (object Stored, object Lookup)[] nonMatchingPairs =
        [
            (Stored, Equivalent),
            ("""{"a":1}""", """{ "a" : 1 }"""),
            ("[1,2]", "[1, 2]"),
            ("""{"Id":1}""", """{"id":1}"""),
            ("""{"id":"AD037C15-1354-4CD7-A069-F24AA1706109"}""", """{"id":"ad037c15-1354-4cd7-a069-f24aa1706109"}"""),
            (new string_id(Equivalent), Stored),
            (new wrapped_id(new string_id(Equivalent)), Stored),
            (JsonSerializer.SerializeToElement(Equivalent), Stored),
            (JsonValue.Create(Equivalent)!, Stored)
        ];
        (object Stored, object Lookup)[] matchingPairs =
        [
            (Stored, Stored),
            ("""{"id":7,"id":7}""", """{"id":7,"id":7}"""),
            (new wrapped_id(new string_id(Stored)), Stored),
            (JsonSerializer.SerializeToElement(Stored), Stored),
            (JsonValue.Create(Stored)!, Stored)
        ];
        _nonMatches = CompareBothWays(nonMatchingPairs);
        _matches = CompareBothWays(matchingPairs);
    }

    [Fact] void should_not_match_different_json_texts() => _nonMatches.ShouldEachConformTo(result => !result);
    [Fact] void should_match_identical_json_text() => _matches.ShouldEachConformTo(result => result);

    static bool[] CompareBothWays((object Stored, object Lookup)[] pairs) => pairs
        .SelectMany(pair => new[] { KeyValueEquality.AreEqual(pair.Stored, pair.Lookup), KeyValueEquality.AreEqual(pair.Lookup, pair.Stored) })
        .ToArray();

    record string_id(string Value) : ConceptAs<string>(Value);
    record wrapped_id(string_id Value) : ConceptAs<string_id>(Value);
}
