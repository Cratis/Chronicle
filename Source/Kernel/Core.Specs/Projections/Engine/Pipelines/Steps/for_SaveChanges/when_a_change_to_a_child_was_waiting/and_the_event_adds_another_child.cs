// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_the_event_adds_another_child : given.a_waiting_change_to_a_child
{
    void Establish() =>
        _changes.AddChild<ExpandoObject>("[children]", "id", Second, [SetName("[children].name", "before")], IndexersFor(Second));

    Task Because() => Save("[children].name", IndexersFor(First));

    [Fact] void should_apply_the_waiting_change() => NameOf(_document, First).ShouldEqual("after");
    [Fact] void should_add_the_other_child() => NameOf(_document, Second).ShouldEqual("before");
    [Fact] void should_remove_the_waiting_change_once() => _futures.Received(1).ResolveFuture(_waiting);
}
