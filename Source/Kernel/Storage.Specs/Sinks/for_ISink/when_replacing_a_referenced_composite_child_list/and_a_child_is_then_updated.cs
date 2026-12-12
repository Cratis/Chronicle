// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_replacing_a_referenced_composite_child_list;

[PerFactSpecificationLifecycle] // Each argument mutates its own seeded parents.
public abstract class and_a_child_is_then_updated<THarness> : a_sink_with_referenced_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_update_only_the_matching_child(bool reordered)
    {
        var replaced = new List<ExpandoObject>
        {
            Child(Target, KeyParts(("id", "a"), ("tenant", G1))),
            Child(Sibling, KeyParts(("id", "a"), ("tenant", G2)))
        };
        await Apply(Root(First), new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("children", null, replaced)]));

        var indexers = Indexers(TargetKey(reordered));
        await Apply(new Key(First, indexers), new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[children].name", Target, Updated, indexers)]));

        (await ChildNames(First)).ShouldEqual<IEnumerable<string>>([Updated, Sibling]);
    }
}
