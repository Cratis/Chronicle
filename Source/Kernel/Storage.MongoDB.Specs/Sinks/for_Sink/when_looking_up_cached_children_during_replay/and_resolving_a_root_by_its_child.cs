// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_cached_children_during_replay.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_cached_children_during_replay;

public class and_resolving_a_root_by_its_child : two_cached_roots_with_different_composite_children
{
    [Theory]
    [InlineData(1, "first")]
    [InlineData(2, "second")]
    [InlineData(3, null)]
    public async Task should_resolve_only_the_root_with_the_matching_child(int number, string? root)
    {
        var result = await _sink.TryFindRootKeyByChildValue("[children].childId", ChildKey(number));

        result.ShouldEqual(root is null ? Option<Key>.None() : new Option<Key>(Root(root)));
    }
}
