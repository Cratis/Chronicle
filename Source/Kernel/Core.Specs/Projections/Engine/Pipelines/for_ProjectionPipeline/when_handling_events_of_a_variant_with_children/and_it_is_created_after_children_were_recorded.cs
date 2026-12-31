// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_handling_events_of_a_variant_with_children;

public class and_it_is_created_after_children_were_recorded : given.a_card_that_is_a_variant
{
    async Task Because()
    {
        await Labelled("bug");
        await Labelled("temporary");
        await TaskAdded("first", "Write it");
        await Unlabelled("temporary");
        await TaskStarted("first", "started");
        await Entered("A card");
    }

    [Fact] void should_store_what_the_creating_event_carries() => StoredCard["title"].ShouldEqual("A card");
    [Fact] void should_hold_the_labels_that_were_not_removed() => StoredLabels.ShouldContainOnly("bug");
    [Fact] void should_hold_the_task() => StoredTasks.Single()["text"].ShouldEqual("Write it");
    [Fact] void should_hold_what_the_task_joined_after_it_was_added() => StoredTasks.Single()["state"].ShouldEqual("started");
}
