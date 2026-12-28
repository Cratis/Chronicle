// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_joining_to_a_stored_event_with_a_subject : given.a_join_to_a_stored_generation_with_inherited_protection
{
    AppendedEvent _joined;

    void Because() => _joined = ResolveJoin(Identifier);

    [Fact]
    void should_release_and_fill_the_joined_payloads_using_their_generations() =>
        ReadPayloads(_joined).ShouldEqual([(Name, 42, false), (Name, 42, false), (Name, 17, false), (Name, 17, false), (Name, 17, false)]);
}
