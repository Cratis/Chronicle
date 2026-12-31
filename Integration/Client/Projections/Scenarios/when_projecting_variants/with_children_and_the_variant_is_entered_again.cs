// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402 // File may only contain a single type

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Observation;
using context = Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_variants.with_children_and_the_variant_is_entered_again.context;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_variants;

[Collection(ChronicleCollection.Name)]
public class with_children_and_the_variant_is_entered_again(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        public const string FirstTask = "first";

        public static readonly Guid Card = Guid.Parse("5b1f2f0e-6f55-4a52-9d0f-0c3c1f6a2b11");
        public static readonly Guid NeverEntered = Guid.Parse("9f0b6c57-1d6e-4f1e-8a57-7c5e7f1d2a90");

        public StagedCardInDoing BeforeEntering;
        public StagedCardInDoing Entered;
        public StagedCardInDone Moved;
        public StagedCardInDoing AfterLeaving;
        public StagedCardInDoing WhileAway;
        public StagedCardInDoing EnteredAgain;
        public StagedCardInDone AfterEnteringAgain;
        public StagedCardInDoing OnlyChildren;

        public override IEnumerable<Type> EventTypes =>
        [
            typeof(StagedCardEnteredDoing),
            typeof(StagedCardEnteredDone),
            typeof(StagedCardLabelled),
            typeof(StagedCardUnlabelled),
            typeof(StagedCardTaskAdded),
            typeof(StagedCardTaskStarted)
        ];

        public override IEnumerable<Type> Projections => [typeof(StagedCardsInDoing), typeof(StagedCardsInDone)];

        async Task Because()
        {
            await EventStore.Projections.GetHandlerFor<StagedCardsInDoing>().WaitTillSubscribed();
            await EventStore.Projections.GetHandlerFor<StagedCardsInDone>().WaitTillSubscribed();

            await Append(NeverEntered, new StagedCardLabelled("bug"));
            OnlyChildren = await Doing(NeverEntered);

            await Append(Card, new StagedCardLabelled("bug"));
            await Append(Card, new StagedCardLabelled("temporary"));
            await Append(Card, new StagedCardUnlabelled("temporary"));
            await Append(Card, new StagedCardTaskAdded(FirstTask, "Write it"));
            BeforeEntering = await Doing(Card);

            await Append(Card, new StagedCardEnteredDoing("A card"));
            await Append(Card, new StagedCardLabelled("urgent"));
            Entered = await Doing(Card);

            await Append(Card, new StagedCardEnteredDone("A card"));
            Moved = await Done(Card);
            AfterLeaving = await Doing(Card);

            await Append(Card, new StagedCardUnlabelled("urgent"));
            await Append(Card, new StagedCardTaskAdded("late", "Added while away"));
            await Append(FirstTask, new StagedCardTaskStarted("started"));
            WhileAway = await Doing(Card);

            await Append(Card, new StagedCardEnteredDoing("A card, again"));
            EnteredAgain = await Doing(Card);
            AfterEnteringAgain = await Done(Card);
        }

        async Task Append(EventSourceId eventSourceId, object @event)
        {
            var result = await EventStore.EventLog.Append(eventSourceId, @event);
            await result.WaitForCompletion();
        }

        Task<StagedCardInDoing> Doing(Guid card) => EventStore.ReadModels.GetInstanceById<StagedCardInDoing>(card.ToString());

        Task<StagedCardInDone> Done(Guid card) => EventStore.ReadModels.GetInstanceById<StagedCardInDone>(card.ToString());
    }

    [Fact] void should_not_create_the_variant_from_children_alone() => Context.OnlyChildren.ShouldBeNull();
    [Fact] void should_not_create_the_variant_before_it_is_entered() => Context.BeforeEntering.ShouldBeNull();
    [Fact] void should_hold_the_labels_recorded_before_and_after_entering() => Context.Entered.Labels.Select(_ => _.Name).ShouldContainOnly("bug", "urgent");
    [Fact] void should_hold_the_task_recorded_before_entering() => Context.Entered.Tasks.Select(_ => _.Id).ShouldContainOnly(context.FirstTask);
    [Fact] void should_bring_the_labels_to_the_variant_it_moves_to() => Context.Moved.Labels.Select(_ => _.Name).ShouldContainOnly("bug", "urgent");
    [Fact] void should_bring_the_tasks_to_the_variant_it_moves_to() => Context.Moved.Tasks.Select(_ => _.Id).ShouldContainOnly(context.FirstTask);
    [Fact] void should_leave_the_variant_it_moves_from() => Context.AfterLeaving.ShouldBeNull();
    [Fact] void should_not_bring_the_variant_back_when_its_children_change() => Context.WhileAway.ShouldBeNull();
    [Fact] void should_hold_what_the_entering_event_carries() => Context.EnteredAgain.Title.ShouldEqual("A card, again");
    [Fact] void should_hold_the_labels_as_they_are_when_entered_again() => Context.EnteredAgain.Labels.Select(_ => _.Name).ShouldContainOnly("bug");
    [Fact] void should_hold_the_tasks_as_they_are_when_entered_again() => Context.EnteredAgain.Tasks.Select(_ => _.Id).ShouldContainOnly(context.FirstTask, "late");
    [Fact] void should_hold_what_a_task_joined_while_away() => Context.EnteredAgain.Tasks.Single(_ => _.Id == context.FirstTask).State.ShouldEqual("started");
    [Fact] void should_leave_the_variant_it_was_in() => Context.AfterEnteringAgain.ShouldBeNull();
}

public class StagedCard;

[EventType]
public record StagedCardEnteredDoing(string Title);

[EventType]
public record StagedCardEnteredDone(string Title);

[EventType]
public record StagedCardLabelled(string Label);

[EventType]
public record StagedCardUnlabelled(string Label);

[EventType]
public record StagedCardTaskAdded(string Task, string Text);

[EventType]
public record StagedCardTaskStarted(string State);

public record StagedCardLabel(string Name);

public record StagedCardTask(string Id, string Text, string State);

public record StagedCardInDoing([property: Key] Guid Id, string Title, IEnumerable<StagedCardTask> Tasks, IEnumerable<StagedCardLabel> Labels);

public record StagedCardInDone([property: Key] Guid Id, string Title, IEnumerable<StagedCardTask> Tasks, IEnumerable<StagedCardLabel> Labels);

public class StagedCardsInDoing : IProjectionFor<StagedCardInDoing>
{
    public void Define(IProjectionBuilderFor<StagedCardInDoing> builder) => builder
        .VariantOf<StagedCard>(card => card.Id)
        .EntersOn<StagedCardEnteredDoing>()
        .Children(card => card.Tasks, tasks => tasks
            .IdentifiedBy(task => task.Id)
            .From<StagedCardTaskAdded>(from => from
                .UsingKey(@event => @event.Task)
                .Set(task => task.Text).To(@event => @event.Text))
            .Join<StagedCardTaskStarted>(join => join.Set(task => task.State).To(@event => @event.State)))
        .Children(card => card.Labels, labels => labels
            .IdentifiedBy(label => label.Name)
            .From<StagedCardLabelled>(from => from.UsingKey(@event => @event.Label))
            .RemovedWith<StagedCardUnlabelled>(removed => removed.UsingKey(@event => @event.Label)));
}

public class StagedCardsInDone : IProjectionFor<StagedCardInDone>
{
    public void Define(IProjectionBuilderFor<StagedCardInDone> builder) => builder
        .VariantOf<StagedCard>(card => card.Id)
        .EntersOn<StagedCardEnteredDone>()
        .Children(card => card.Tasks, tasks => tasks
            .IdentifiedBy(task => task.Id)
            .From<StagedCardTaskAdded>(from => from
                .UsingKey(@event => @event.Task)
                .Set(task => task.Text).To(@event => @event.Text))
            .Join<StagedCardTaskStarted>(join => join.Set(task => task.State).To(@event => @event.State)))
        .Children(card => card.Labels, labels => labels
            .IdentifiedBy(label => label.Name)
            .From<StagedCardLabelled>(from => from.UsingKey(@event => @event.Label))
            .RemovedWith<StagedCardUnlabelled>(removed => removed.UsingKey(@event => @event.Label)));
}
