// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_a_root_by_composite_child_value_within_a_root;

public abstract class and_a_sibling_differs_in_one_part<THarness> : a_sink_with_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    bool _found;

    async Task Because() => _found = (await _sink.TryFindRootKeyByChildValueInRoot(ChildPath, KeyParts(("id", "a"), ("tenant", G9)), Root(First))).HasValue;

    [Fact] public void should_not_find_a_root() => _found.ShouldBeFalse();
}
