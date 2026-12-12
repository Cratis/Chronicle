// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_a_root_by_composite_child_value_within_a_root;

public abstract class and_a_part_is_a_guid_given_as_text<THarness> : a_sink_with_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    object? _root;

    async Task Because()
    {
        var result = await _sink.TryFindRootKeyByChildValueInRoot(ChildPath, KeyParts(("tenant", G3.ToString())), Root(Other));
        _root = result.TryGetValue(out var key) ? key.Value : null;
    }

    [Fact] public void should_find_the_root_holding_the_matching_child() => _root.ShouldEqual(Other);
}
