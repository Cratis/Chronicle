// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_a_root_by_referenced_composite_child_value;

public abstract class and_a_part_is_a_guid_given_as_text<THarness> : a_sink_with_referenced_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    object? _root;

    async Task Because()
    {
        var result = await _sink.TryFindRootKeyByChildValue(ChildPath, KeyParts(("tenant", G3.ToString())));
        _root = result.TryGetValue(out var key) ? key.Value : null;
    }

    [Fact] public void should_find_the_root_holding_the_matching_child() => _root.ShouldEqual(Other);
}
