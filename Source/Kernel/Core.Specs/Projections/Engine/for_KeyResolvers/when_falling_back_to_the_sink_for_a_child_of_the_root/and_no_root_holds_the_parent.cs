// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_child_of_the_root;

public class and_no_root_holds_the_parent : given.a_child_of_the_root_without_parent_history
{
    KeyResolverResult _result;

    void Establish() => AddRoot("root-other", "unrelated");

    async Task Because() => _result = await Resolve(ChildEventSourceId);

    [Fact] void should_defer_the_child() => _result.ShouldBeOfExactType<DeferredKey>();
    [Fact] void should_wait_for_the_parent_key() => ((DeferredKey)_result).Future.ParentKey.Value.ShouldEqual(ParentKey);
    [Fact] void should_target_hubs_by_hub_id() => ((DeferredKey)_result).Future.IdentifiedByProperty.ShouldEqual((PropertyPath)"hubId");
    [Fact] void should_match_the_parent_by_the_child_identifier() => ((DeferredKey)_result).Future.ParentIdentifiedByProperty.ShouldEqual((PropertyPath)"hubId");
    [Fact] void should_check_the_event_root_once() => ScopedFallbackCalls.ShouldEqual(1);
    [Fact] void should_search_across_roots_once() => UnscopedFallbackCalls.ShouldEqual(1);
}
