// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_the_event_adds_the_child_holding_that_child : given.a_waiting_change_to_a_child
{
    const string Grandchild = "grandchild";

    void Establish() =>
        _changes.AddChild<ExpandoObject>("[children]", "id", Second, [SetName("[children].name", "before")], IndexersFor(Second), With(Child(Second), "children", Child(Grandchild)));

    Task Because() => Save("[children].[children].name", new([new ArrayIndexer("[children]", "id", Second), new ArrayIndexer("[children].[children]", "id", Grandchild)]));

    [Fact] void should_apply_the_waiting_change() => NameOf(ChildOf(_document, "children", Second)!, Grandchild).ShouldEqual("after");
    [Fact] void should_not_change_the_added_child() => NameOf(_document, Second).ShouldEqual("before");
    [Fact] void should_remove_the_waiting_change_once() => _futures.Received(1).ResolveFuture(_waiting);
}
