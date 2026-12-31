// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario.when_projecting_variants.when_a_variant_has_children;

public class and_it_is_entered_again : Specification
{
    ReadModelScenario<CardInDoing> _doing;
    ReadModelScenario<CardInDone> _done;
    EventSourceId _card;
    EventSourceId _task;
    CardInDoing _result;

    void Establish()
    {
        _doing = new ReadModelScenario<CardInDoing>();
        _done = new ReadModelScenario<CardInDone>();
        _card = EventSourceId.New();
        _task = EventSourceId.New();
    }

    async Task Because()
    {
        var beforeLeaving = new object[]
        {
            new CardEnteredDoing("A card"),
            new CardLabelled("bug"),
            new CardLabelled("urgent"),
            new CardTaskAdded(_task.Value, "Write it"),
            new CardTaskAdded("dropped", "Never mind"),
            new CardEnteredDone("A card")
        };
        var whileAway = new object[]
        {
            new CardUnlabelled("urgent"),
            new CardTaskRemoved("dropped"),
            new CardTaskAdded("late", "Added while away")
        };

        await _doing.Given.ForEventSource(_card).Events(beforeLeaving);
        await _doing.Given.ForEventSource(_card).Events(whileAway);
        await _doing.Given.ForEventSource(_task).Events(new CardTaskStarted());
        await _doing.Given.ForEventSource(_card).Events(new CardEnteredDoing("A card, again"));

        await _done.Given.ForEventSource(_card).Events(beforeLeaving);
        await _done.Given.ForEventSource(_card).Events(whileAway);
        await _done.Given.ForEventSource(_card).Events(new CardEnteredDoing("A card, again"));

        _result = _doing.InstanceForEventSourceId(_card)!;
    }

    [Fact] void should_create_the_variant_again() => _result.Title.ShouldEqual("A card, again");
    [Fact] void should_hold_the_labels_as_they_are_now() => _result.Labels.Select(label => label.Name).ShouldContainOnly("bug");
    [Fact] void should_hold_the_tasks_as_they_are_now() => _result.Tasks.Select(task => task.Id).ShouldContainOnly(_task.Value, "late");
    [Fact] void should_hold_what_a_task_joined_while_away() => _result.Tasks.Single(task => task.Id == _task.Value).State.ShouldEqual("started");
    [Fact] void should_leave_the_variant_it_was_in() => _done.InstanceForEventSourceId(_card).ShouldBeNull();
}
