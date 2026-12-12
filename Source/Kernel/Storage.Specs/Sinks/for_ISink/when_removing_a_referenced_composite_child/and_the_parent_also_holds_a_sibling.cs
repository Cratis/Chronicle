// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_referenced_composite_child;

[PerFactSpecificationLifecycle] // Each argument mutates its own seeded parents.
public abstract class and_the_parent_also_holds_a_sibling<THarness> : a_sink_with_referenced_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_remove_only_the_matching_child(bool reordered)
    {
        var key = TargetKey(reordered);
        await Apply(new Key(First, Indexers(key)), new ChildRemoved(Child(Target, key), Children, Identifier, key));

        (await ChildNames(First)).ShouldEqual<IEnumerable<string>>([Sibling]);
        (await ChildNames(Second)).ShouldEqual<IEnumerable<string>>([Target]);
    }
}
