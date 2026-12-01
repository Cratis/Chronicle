// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex;

public class when_a_child_moves_between_cached_roots : an_index_over_a_cache
{
    string[] _before;
    string[] _after;

    void Establish()
    {
        Put("a", Doc(("children", Items(Doc(("childId", "c-1"))))));
        Put("b", Doc(("children", Items())));
    }

    void Because()
    {
        _before = Find("children.childId", "c-1");
        Put("a", Doc(("children", Items())));
        Put("b", Doc(("children", Items(Doc(("childId", "c-1"))))));
        _after = Find("children.childId", "c-1");
    }

    [Fact] void should_have_found_the_child_under_its_first_root() => _before.ShouldEqual(["a"]);
    [Fact] void should_follow_a_child_moved_between_roots() => _after.ShouldEqual(["b"]);
}
