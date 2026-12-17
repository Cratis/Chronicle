// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Dynamic.for_ExpandoObjectExtensions;

public class when_matching_string_identities_holding_json_text : Specification
{
    const string Stored = """{"a":1,"b":2}""";
    const string Equivalent = """{"b":2,"a":1}""";
    ExpandoObject _child;
    (bool Contains, ExpandoObject? Item) _differentText;
    (bool Contains, ExpandoObject? Item) _sameText;

    void Establish()
    {
        dynamic child = new ExpandoObject();
        child.id = Stored;
        _child = child;
    }

    void Because()
    {
        _differentText = CheckLookup(_child, Equivalent);
        _sameText = CheckLookup(_child, Stored);
    }

    [Fact] void should_not_contain_an_identity_with_different_json_text() => _differentText.Contains.ShouldBeFalse();
    [Fact] void should_not_get_an_item_with_different_json_text() => _differentText.Item.ShouldBeNull();
    [Fact] void should_contain_an_identity_with_identical_json_text() => _sameText.Contains.ShouldBeTrue();
    [Fact] void should_get_the_child_with_identical_json_text() => ReferenceEquals(_sameText.Item, _child).ShouldBeTrue();

    static (bool Contains, ExpandoObject? Item) CheckLookup(ExpandoObject child, object lookup)
    {
        ExpandoObject[] children = [child];
        return (children.Contains(new PropertyPath("id"), lookup), children.GetItem(new PropertyPath("id"), lookup));
    }
}
