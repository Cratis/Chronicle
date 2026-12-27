// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_the_event_removes_another_child : given.a_waiting_change_to_a_child
{
    protected override string[] StoredChildren => [First, Second];

    void Establish() => _changes.RemoveChild("[children]", "id", Second, ArrayIndexers.NoIndexers);

    Task Because() => Save();

    [Fact] void should_apply_the_waiting_change() => NameOf(First).ShouldEqual("after");
    [Fact] void should_remove_the_other_child() => NameOf(Second).ShouldBeNull();
    [Fact] void should_remove_the_waiting_change_once() => _futures.Received(1).ResolveFuture(_waiting);
}
