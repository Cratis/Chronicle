// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_handling_events_of_a_variant_with_children;

public class and_it_is_created_again : given.a_card_that_is_a_variant
{
    bool _storedWhileAway;

    async Task Because()
    {
        await Entered("A card");
        await Labelled("bug");
        await Labelled("urgent");
        await TaskAdded("first", "Write it");
        await Left();
        await Unlabelled("urgent");
        await TaskAdded("late", "Added while away");
        await TaskStarted("first", "started");
        _storedWhileAway = IsStored;
        await Entered("A card, again");
    }

    [Fact] void should_not_store_an_instance_while_it_is_away() => _storedWhileAway.ShouldBeFalse();
    [Fact] void should_store_what_the_creating_event_carries() => StoredCard["title"].ShouldEqual("A card, again");
    [Fact] void should_hold_the_labels_as_they_are_now() => StoredLabels.ShouldContainOnly("bug");
    [Fact] void should_hold_the_tasks_as_they_are_now() => StoredTasks.Select(task => (string)task["id"]!).ShouldContainOnly("first", "late");
    [Fact] void should_hold_what_a_task_joined_while_away() => StoredTasks.Single(task => (string)task["id"]! == "first")["state"].ShouldEqual("started");
}
