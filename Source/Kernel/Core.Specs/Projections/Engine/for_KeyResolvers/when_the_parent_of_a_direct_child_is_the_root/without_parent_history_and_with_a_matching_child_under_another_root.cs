// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_the_parent_of_a_direct_child_is_the_root;

/// <summary>
/// Characterizes today's behavior for #6413.
/// </summary>
public class without_parent_history_and_with_a_matching_child_under_another_root : given.a_root_in_the_sink
{
    KeyResolverResult _result;

    void Establish() => AddRoot(OtherRootKey, ParentKey);

    async Task Because() => _result = await Resolve(ParentKey);

    [Fact] void should_place_the_child_under_the_other_root() => _result.ShouldEqual(new ResolvedKey(ChildPlacement(OtherRootKey)));
    [Fact] void should_query_the_child_collection_for_the_parent_key() => SinkQueries.ShouldEqual([ExistingChildQuery, ParentQueryInEventRoot, ParentQueryAcrossRoots]);
}
