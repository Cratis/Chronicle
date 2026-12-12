// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children;

/// <summary>
/// Finding the root of a child stored before referenced collections were typed.
/// </summary>
/// <param name="fixture">The MongoDB fixture.</param>
public class and_finding_a_root(MongoDBFixture fixture) : a_sink_with_legacy_referenced_children(fixture)
{
    object? _added;
    object? _replaced;

    async Task Because()
    {
        var added = await _sink.TryFindRootKeyByChildValue(ChildPath, KeyParts(("tenant", LegacySibling.ToString()), ("id", "a")));
        _added = added.TryGetValue(out var addedKey) ? addedKey.Value : null;
        var replaced = await _sink.TryFindRootKeyByChildValue(ChildPath, KeyParts(("id", "a"), ("tenant", LegacyReplaced.ToString())));
        _replaced = replaced.TryGetValue(out var replacedKey) ? replacedKey.Value : null;
    }

    [Fact] void should_find_the_root_of_a_child_added_one_by_one() => _added.ShouldEqual(Added);
    [Fact] void should_find_the_root_of_a_child_of_a_replaced_list() => _replaced.ShouldEqual(Replaced);
}
