// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_the_event_adds_a_child_with_the_same_key_to_another_parent : given.a_waiting_change_to_a_child
{
    const string SharedKey = "shared";

    protected override ExpandoObject Stored =>
        With(new ExpandoObject(), "parents", With(Child(First), "children", Child(SharedKey)), With(Child(Second), "children"));

    void Establish() =>
        _changes.AddChild<ExpandoObject>("[parents].[children]", "id", SharedKey, [SetName("[parents].[children].name", "before")], Beneath(Second));

    Task Because() => Save("[parents].[children].name", Beneath(First));

    [Fact] void should_apply_the_waiting_change() => NameOf(ChildOf(_document, "parents", First)!, SharedKey).ShouldEqual("after");
    [Fact] void should_not_change_the_added_child() => NameOf(ChildOf(_document, "parents", Second)!, SharedKey).ShouldEqual("before");

    static ArrayIndexers Beneath(string parent) =>
        new([new ArrayIndexer("[parents]", "id", parent), new ArrayIndexer("[parents].[children]", "id", SharedKey)]);
}
