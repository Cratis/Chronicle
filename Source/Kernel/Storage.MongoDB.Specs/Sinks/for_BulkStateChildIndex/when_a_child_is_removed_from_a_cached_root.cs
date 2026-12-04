// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex;

public class when_a_child_is_removed_from_a_cached_root : an_index_over_a_cache
{
    string[] _before;
    string[] _after;

    void Establish() => Put("a", Doc(("children", Items(Doc(("childId", "c-1"))))));

    void Because()
    {
        _before = Find("children.childId", "c-1");
        Put("a", Doc(("children", Items())));
        _after = Find("children.childId", "c-1");
    }

    [Fact] void should_have_found_the_child_before() => _before.ShouldEqual(["a"]);
    [Fact] void should_not_find_a_child_after_it_is_removed() => _after.ShouldBeEmpty();
}
