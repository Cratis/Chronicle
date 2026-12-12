// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_referenced_scalar_child;

public abstract class and_the_identifier_is_guid_text<THarness> : a_sink_with_referenced_scalar_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    string[] _names;

    async Task Because()
    {
        var identifier = G1.ToString();
        var indexers = new ArrayIndexers([new ArrayIndexer(Items, Identifier, identifier)]);
        await Apply(new Key(Parent, indexers), new ChildRemoved(new System.Dynamic.ExpandoObject(), Items, Identifier, identifier));
        _names = await ItemNames();
    }

    [Fact] public void should_remove_only_the_matching_child() => _names.ShouldEqual<IEnumerable<string>>([Sibling]);
}
