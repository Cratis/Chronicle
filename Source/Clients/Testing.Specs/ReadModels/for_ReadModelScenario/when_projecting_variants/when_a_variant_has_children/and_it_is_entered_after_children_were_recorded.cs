// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario.when_projecting_variants.when_a_variant_has_children;

public class and_it_is_entered_after_children_were_recorded : Specification
{
    ReadModelScenario<CardInDoing> _doing;
    EventSourceId _card;
    CardInDoing _result;

    void Establish()
    {
        _doing = new ReadModelScenario<CardInDoing>();
        _card = EventSourceId.New();
    }

    async Task Because()
    {
        await _doing.Given.ForEventSource(_card).Events(
            new CardLabelled("bug"),
            new CardLabelled("temporary"),
            new CardTaskAdded("first", "Write it"),
            new CardUnlabelled("temporary"),
            new CardEnteredDoing("A card"));
        _result = _doing.InstanceForEventSourceId(_card)!;
    }

    [Fact] void should_create_the_variant() => _result.Title.ShouldEqual("A card");
    [Fact] void should_hold_the_labels_that_were_not_removed() => _result.Labels.Select(label => label.Name).ShouldContainOnly("bug");
    [Fact] void should_hold_the_tasks() => _result.Tasks.Select(task => task.Id).ShouldContainOnly("first");
    [Fact] void should_hold_what_the_task_carries() => _result.Tasks.Single().Text.ShouldEqual("Write it");
}
