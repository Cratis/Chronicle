// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_updating_a_referenced_composite_child;

public abstract class and_the_parts_are_in_another_order<THarness> : a_sink_with_referenced_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    string[] _names;

    async Task Because()
    {
        var indexers = Indexers(TargetKey(reordered: true));
        var changed = new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[children].name", Target, Updated, indexers)]);
        await Apply(new Key(First, indexers), changed);
        _names = await ChildNames(First);
    }

    [Fact] public void should_only_update_the_matching_child() => _names.ShouldEqual<IEnumerable<string>>([Updated, Sibling]);
}
