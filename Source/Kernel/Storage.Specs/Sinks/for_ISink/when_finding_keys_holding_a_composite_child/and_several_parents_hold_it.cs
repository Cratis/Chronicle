// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_keys_holding_a_composite_child;

public abstract class and_several_parents_hold_it<THarness> : a_sink_with_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_find_both_parents(bool reordered)
    {
        var keys = await _sink.FindKeysHoldingChild(Removal(TargetKey(reordered)));
        keys.Select(key => (string)key.Value).Order().ShouldEqual<IEnumerable<string>>([First, Second]);
    }
}
