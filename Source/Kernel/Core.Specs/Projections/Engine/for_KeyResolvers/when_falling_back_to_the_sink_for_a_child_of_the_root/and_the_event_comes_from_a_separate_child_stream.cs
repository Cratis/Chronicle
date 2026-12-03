// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_child_of_the_root;

public class and_the_event_comes_from_a_separate_child_stream : given.a_child_of_the_root_without_parent_history
{
    KeyResolverResult _result;

    void Establish()
    {
        AddRoot(RootKey, ParentKey);
        AddRoot("root-other", "unrelated");
    }

    async Task Because() => _result = await Resolve(ChildEventSourceId);

    [Fact]
    void should_resolve_the_root_holding_the_parent_and_the_hub_placement()
    {
        TestContext.Current.TestOutputHelper?.WriteLine($"Result: {_result}; scoped: {ScopedFallbackCalls}; unscoped: {UnscopedFallbackCalls}");
        _result.ShouldEqual(new ResolvedKey(ExpectedKey));
    }

    [Fact] void should_check_the_event_root_once() => ScopedFallbackCalls.ShouldEqual(1);
    [Fact] void should_search_across_roots_once() => UnscopedFallbackCalls.ShouldEqual(1);
}
