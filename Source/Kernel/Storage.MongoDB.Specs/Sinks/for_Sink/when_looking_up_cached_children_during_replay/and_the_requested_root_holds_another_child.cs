// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_cached_children_during_replay.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_cached_children_during_replay;

public class and_the_requested_root_holds_another_child : two_cached_roots_with_different_composite_children
{
    Option<Key> _result;

    async Task Because() => _result = await _sink.TryFindRootKeyByChildValueInRoot("[children].childId", ChildKey(2), Root("first"));

    [Fact] void should_not_resolve_the_root() => _result.HasValue.ShouldBeFalse();
}
