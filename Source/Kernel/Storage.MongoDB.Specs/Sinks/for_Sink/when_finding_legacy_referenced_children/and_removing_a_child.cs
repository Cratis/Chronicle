// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children;

/// <summary>
/// Removing a child stored before referenced collections were typed.
/// </summary>
/// <param name="fixture">The MongoDB fixture.</param>
public class and_removing_a_child(MongoDBFixture fixture) : a_sink_with_legacy_referenced_children(fixture)
{
    string[] _added;
    string[] _replaced;

    async Task Because()
    {
        var reordered = KeyParts(("tenant", Legacy.ToString()), ("id", "a"));
        await Apply(new Key(Added, Indexers(reordered)), new ChildRemoved(Child(Target, reordered), Children, Identifier, reordered));
        _added = await ChildNames(Added);

        var inStoredOrder = KeyParts(("id", "a"), ("tenant", LegacyReplaced.ToString()));
        await Apply(new Key(Replaced, Indexers(inStoredOrder)), new ChildRemoved(Child(Target, inStoredOrder), Children, Identifier, inStoredOrder));
        _replaced = await ChildNames(Replaced);
    }

    [Fact] void should_remove_a_child_added_one_by_one_whatever_the_part_order() => _added.ShouldEqual<IEnumerable<string>>([Sibling]);
    [Fact] void should_remove_a_child_of_a_replaced_list() => _replaced.ShouldEqual<IEnumerable<string>>([Sibling]);
}
