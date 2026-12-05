// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_the_parent_of_a_direct_child_is_the_root;

/// <summary>
/// Resolves a direct child using the root key when there is no parent history.
/// </summary>
public class without_parent_history : given.a_root_in_the_sink
{
    KeyResolverResult _result;

    async Task Because() => _result = await Resolve(ParentKey);

    [Fact] void should_place_the_child_under_the_root_with_the_parent_key() => _result.ShouldEqual(new ResolvedKey(ChildPlacement(ParentKey)));
    [Fact] void should_not_query_the_child_collection_for_the_parent_key() => SinkQueries.ShouldEqual([ExistingChildQuery]);
}
