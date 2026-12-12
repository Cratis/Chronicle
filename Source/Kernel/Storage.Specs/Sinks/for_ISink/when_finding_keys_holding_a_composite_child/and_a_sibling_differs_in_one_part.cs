// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_keys_holding_a_composite_child;

public abstract class and_a_sibling_differs_in_one_part<THarness> : a_sink_with_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    IEnumerable<string> _roots;

    async Task Because()
    {
        var keys = await _sink.FindKeysHoldingChild(Removal(KeyParts(("id", "a"), ("tenant", G2))));
        _roots = keys.Select(key => (string)key.Value).ToArray();
    }

    [Fact] public void should_only_find_the_parent_holding_the_sibling() => _roots.ShouldEqual<IEnumerable<string>>([First]);
}
