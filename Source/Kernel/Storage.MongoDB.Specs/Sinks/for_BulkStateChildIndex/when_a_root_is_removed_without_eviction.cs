// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateChildIndex;

public class when_a_root_is_removed_without_eviction : an_index_over_a_cache
{
    string[] _before;
    string[] _after;

    void Establish() => Put("a", Doc(("joinKey", "j")));

    void Because()
    {
        _before = Find("joinKey", "j");
        RemoveSilently("a");
        _after = Find("joinKey", "j");
    }

    [Fact] void should_have_found_the_root_before() => _before.ShouldEqual(["a"]);
    [Fact] void should_not_find_a_root_removed_from_the_cache_without_notification() => _after.ShouldBeEmpty();
}
