// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_child_of_the_root;

public class and_the_event_root_holds_the_parent : given.a_child_of_the_root_without_parent_history
{
    KeyResolverResult _result;

    void Establish() => AddRoot(RootKey, ParentKey);

    async Task Because() => _result = await Resolve(RootKey);

    [Fact] void should_resolve_the_root_and_hub_placement() => ((ResolvedKey)_result).Key.ShouldEqual(ExpectedKey);
    [Fact] void should_check_the_event_root_once() => ScopedFallbackCalls.ShouldEqual(1);
    [Fact] void should_not_search_across_roots() => UnscopedFallbackCalls.ShouldEqual(0);
}
