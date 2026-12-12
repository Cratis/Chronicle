// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_composite_child_from_all;

[PerFactSpecificationLifecycle] // Each argument mutates its own seeded parents.
public abstract class and_no_child_holds_the_exact_key<THarness> : a_sink_with_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    [Theory]
    [InlineData("c", false)]
    [InlineData("d", true)]
    public async Task should_leave_the_children_in_place(string id, bool splitAcrossChildren)
    {
        var key = KeyParts(("id", id), ("tenant", splitAcrossChildren ? G3 : G1));
        await Apply(Root(Other), Removal(key));

        (await ChildNames(Other)).ShouldEqual<IEnumerable<string>>(["other-child", "extra-part", "id-only", "tenant-only"]);
    }
}
