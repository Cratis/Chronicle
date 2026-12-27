// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_the_event_adds_that_child : given.a_waiting_change_to_a_child
{
    IDictionary<string, object?> _added;

    void Establish() =>
        _changes.AddChild<ExpandoObject>("[children]", "id", Second, [SetName("[children].name", "before")], IndexersFor(Second));

    async Task Because()
    {
        await Save("[children].name", IndexersFor(Second));
        _added = (ExpandoObject)_changes.Changes.OfType<ChildAdded>().Single().Child;
    }

    [Fact] void should_apply_the_waiting_change() => NameOf(_document, Second).ShouldEqual("after");
    [Fact] void should_save_it_as_part_of_the_added_child() => _added["name"].ShouldEqual("after");
    [Fact] void should_remove_the_waiting_change_once() => _futures.Received(1).ResolveFuture(_waiting);
}
