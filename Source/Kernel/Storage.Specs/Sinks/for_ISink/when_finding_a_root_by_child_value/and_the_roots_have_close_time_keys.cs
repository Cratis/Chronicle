// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_keys_holding_a_child.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_a_root_by_child_value;

public abstract class and_the_roots_have_close_time_keys<THarness> : a_sink_with_close_time_keyed_parents<THarness>
    where THarness : ISinkHarness, new()
{
    const string ChildPath = "[children].childId";
    Option<Key> _found;
    Option<Key> _foundWithinRoot;

    async Task Because()
    {
        _found = await _sink.TryFindRootKeyByChildValue(ChildPath, OnlyOnSecond);
        _foundWithinRoot = await _sink.TryFindRootKeyByChildValueInRoot(ChildPath, OnlyOnSecond, _second);
    }

    [Fact] public void should_find_the_root_by_the_key_it_was_written_with() => TextOfFound(_found).ShouldEqual(TextOf(_second));
    [Fact] public void should_find_it_within_the_root_by_the_key_it_was_written_with() => TextOfFound(_foundWithinRoot).ShouldEqual(TextOf(_second));

    string TextOfFound(Option<Key> found) => found.TryGetValue(out var key) ? TextOf(key) : "none";
}
