// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_joining_to_a_stored_event_without_a_subject : given.a_join_to_a_stored_generation_with_inherited_protection
{
    AppendedEvent _joined;

    void Because() => _joined = ResolveJoin(Subject.NotSet);

    [Fact]
    void should_preserve_ciphertext_and_fill_only_unprotected_defaults_per_generation() =>
        ReadPayloads(_joined).ShouldEqual([(ProtectedName, 42, false), (ProtectedName, 42, false), (ProtectedName, 17, false), (ProtectedName, 17, false), (ProtectedName, 17, false)]);
}
