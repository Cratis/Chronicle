// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_ChildKeyComparison;

public class when_comparing_strings_holding_equivalent_json_text : Specification
{
    const string First = """{"a":1,"b":2}""";
    const string Second = """{"b":2,"a":1}""";
    bool _search;
    bool _identifier;
    bool _removal;
    bool _indexedRemoval;
    bool _sameText;
    bool _encodedComposite;

    void Because()
    {
        dynamic composite = new ExpandoObject();
        composite.b = 2;
        composite.a = 1;
        _search = JsonColumnSearch.CompareLoose(First, Second);
        _identifier = ChildIdentifier.For(new PropertyPath("id"), Second).Matches(First, true);
        _removal = ChildRemovalMatching.Matches(First, Second, Second);
        _indexedRemoval = ChildIdentifier.For(new PropertyPath("id"), Second).Matches(First, false);
        _sameText = JsonColumnSearch.CompareLoose(First, First);
        _encodedComposite = JsonColumnSearch.CompareLoose(First, (object)composite);
    }

    [Fact] void should_not_match_in_json_column_search() => _search.ShouldBeFalse();
    [Fact] void should_not_match_an_eager_child_identifier() => _identifier.ShouldBeFalse();
    [Fact] void should_not_match_a_removal() => _removal.ShouldBeFalse();
    [Fact] void should_not_match_a_lazy_child_identifier() => _indexedRemoval.ShouldBeFalse();
    [Fact] void should_match_the_same_text() => _sameText.ShouldBeTrue();
    [Fact] void should_still_match_a_composite_against_its_encoded_json_text() => _encodedComposite.ShouldBeTrue();
}
