// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Dynamic;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_nested_parent;

public class and_the_ancestor_has_no_identifier : given.a_nested_parent_in_the_sink
{
    KeyResolverResult _result;

    async Task Because()
    {
        var document = new
        {
            id = RootKey,
            features = new[] { new { slices = new[] { new { sliceId = SliceKey } } } }
        }.AsExpandoObject();
        _result = await ResolveFrom(document);
    }

    [Fact] void should_defer_the_event() => _result.ShouldBeOfExactType<DeferredKey>();
    [Fact] void should_wait_for_the_intended_parent() => ((DeferredKey)_result).Future.ParentKey.Value.ShouldEqual(SliceKey);
}
