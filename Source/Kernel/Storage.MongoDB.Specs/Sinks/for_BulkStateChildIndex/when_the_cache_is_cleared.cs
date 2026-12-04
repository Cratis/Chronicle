// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex;

public class when_the_cache_is_cleared : an_index_over_a_cache
{
    string[] _before;
    string[] _after;

    void Establish() => Put("a", Doc(("joinKey", "j")));

    void Because()
    {
        _before = Find("joinKey", "j");
        cache.Clear();
        index.Clear();
        _after = Find("joinKey", "j");
    }

    [Fact] void should_have_found_the_root_before() => _before.ShouldEqual(["a"]);
    [Fact] void should_not_find_anything_after_clear() => _after.ShouldBeEmpty();
}
