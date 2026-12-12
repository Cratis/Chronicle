// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children;

/// <summary>
/// Updating a child stored before referenced collections were typed.
/// </summary>
/// <param name="fixture">The MongoDB fixture.</param>
public class and_updating_a_child(MongoDBFixture fixture) : a_sink_with_legacy_referenced_children(fixture)
{
    string[] _added;
    string[] _replaced;

    async Task Because()
    {
        var reordered = Indexers(KeyParts(("tenant", Legacy.ToString()), ("id", "a")));
        await Apply(new Key(Added, reordered), new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[children].name", Target, Updated, reordered)]));
        _added = await ChildNames(Added);

        var inStoredOrder = Indexers(KeyParts(("id", "a"), ("tenant", LegacyReplaced.ToString())));
        await Apply(new Key(Replaced, inStoredOrder), new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[children].name", Target, Updated, inStoredOrder)]));
        _replaced = await ChildNames(Replaced);
    }

    [Fact] void should_update_a_child_added_one_by_one_whatever_the_part_order() => _added.ShouldEqual<IEnumerable<string>>([Updated, Sibling]);
    [Fact] void should_update_a_child_of_a_replaced_list() => _replaced.ShouldEqual<IEnumerable<string>>([Updated, Sibling]);
}
