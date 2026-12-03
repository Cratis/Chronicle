// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_child_of_the_root;

public class and_several_roots_hold_the_parent : given.a_child_of_the_root_without_parent_history
{
    KeyResolverResult _result;

    void Establish()
    {
        AddRoot("root-a", ParentKey);
        AddRoot("root-b", ParentKey);
    }

    async Task Because() => _result = await Resolve(ChildEventSourceId);

    [Fact]
    void should_resolve_one_root_holding_the_parent()
    {
        TestContext.Current.TestOutputHelper?.WriteLine($"Result: {_result}; scoped: {ScopedFallbackCalls}; unscoped: {UnscopedFallbackCalls}");
        new[] { "root-a", "root-b" }.ShouldContain(((ResolvedKey)_result).Key.Value);
    }
}
