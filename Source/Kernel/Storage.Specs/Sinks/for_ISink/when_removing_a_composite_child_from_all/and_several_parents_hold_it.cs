// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_composite_child_from_all;

[PerFactSpecificationLifecycle] // Each argument mutates its own seeded parents.
public abstract class and_several_parents_hold_it<THarness> : a_sink_with_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_only_remove_the_matching_child_from_its_parents(bool reordered)
    {
        await Apply(Root(First), Removal(TargetKey(reordered)));

        (await ChildNames(First)).ShouldEqual<IEnumerable<string>>([Sibling]);
        (await ChildNames(Second)).ShouldBeEmpty();
        (await ChildNames(Other)).ShouldEqual<IEnumerable<string>>(["other-child", "extra-part", "id-only", "tenant-only"]);
    }
}
