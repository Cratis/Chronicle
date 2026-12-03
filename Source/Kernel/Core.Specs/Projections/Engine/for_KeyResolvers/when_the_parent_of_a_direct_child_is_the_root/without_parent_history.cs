// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_the_parent_of_a_direct_child_is_the_root;

/// <summary>
/// Characterizes today's behavior for #6413.
/// </summary>
public class without_parent_history : given.a_root_in_the_sink
{
    KeyResolverResult _result;

    async Task Because() => _result = await Resolve(ParentKey);

    [Fact] void should_defer_the_child() => _result.ShouldBeOfExactType<DeferredKey>();
    [Fact] void should_wait_for_the_root_key() => ((DeferredKey)_result).Future.ParentKey.Value.ShouldEqual(ParentKey);
    [Fact] void should_query_the_child_collection_for_the_parent_key() => SinkQueries.ShouldEqual([ExistingChildQuery, ParentQueryInEventRoot, ParentQueryAcrossRoots]);
}
