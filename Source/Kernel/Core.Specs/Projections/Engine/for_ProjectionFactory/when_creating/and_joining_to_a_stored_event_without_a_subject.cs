// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_joining_to_a_stored_event_without_a_subject : given.a_join_to_a_stored_generation_with_inherited_protection
{
    IDictionary<string, object?> _joinedContent;

    void Because() => _joinedContent = ResolveJoin(Subject.NotSet);

    [Fact] void should_not_fill_the_protected_property() => _joinedContent.ContainsKey("name").ShouldBeFalse();
    [Fact] void should_fill_the_unprotected_property() => _joinedContent["quantity"].ShouldEqual(42);
}
