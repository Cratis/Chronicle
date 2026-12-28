// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_joining_to_an_erased_subject : given.a_join_to_a_stored_generation_with_inherited_protection
{
    AppendedEvent _joined;

    async Task Establish()
    {
        await _keys.RecordErasureFor("store", "namespace", Identifier);
        await _keys.DeleteFor("store", "namespace", Identifier);
    }

    void Because() => _joined = ResolveJoin(Identifier);

    [Fact]
    void should_empty_erased_values_and_fill_only_unprotected_defaults_per_generation() =>
        ReadPayloads(_joined).ShouldEqual([(string.Empty, 42, false), (string.Empty, 42, false), (string.Empty, 17, false), (string.Empty, 17, false), (string.Empty, 17, false)]);
}
