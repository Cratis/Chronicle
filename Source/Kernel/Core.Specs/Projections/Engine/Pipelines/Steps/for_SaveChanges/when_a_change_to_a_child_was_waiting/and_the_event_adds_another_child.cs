// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_the_event_adds_another_child : given.a_waiting_change_to_a_child
{
    void Establish() => AddChild(_changes, Second);

    Task Because() => Save();

    [Fact] void should_apply_the_waiting_change() => NameOf(First).ShouldEqual("after");
    [Fact] void should_add_the_other_child() => NameOf(Second).ShouldEqual("before");
    [Fact] void should_remove_the_waiting_change_once() => _futures.Received(1).ResolveFuture(_waiting);
}
