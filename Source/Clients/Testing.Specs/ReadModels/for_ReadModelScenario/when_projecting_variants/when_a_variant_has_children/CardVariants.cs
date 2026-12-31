// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable SA1402 // File may only contain a single type

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario.when_projecting_variants.when_a_variant_has_children;

public class Card;

[EventType]
public record CardEnteredDoing(string Title);

[EventType]
public record CardEnteredDone(string Title);

[EventType]
public record CardLabelled(string Label);

[EventType]
public record CardUnlabelled(string Label);

[EventType]
public record CardTaskAdded(string Task, string Text);

[EventType]
public record CardTaskRemoved(string Task);

[EventType]
public record CardTaskStarted;

public record CardLabel(string Name);

public record CardTask(string Id, string Text, string State);

public record CardInDoing([property: Key] string Id, string Title, IEnumerable<CardTask> Tasks, IEnumerable<CardLabel> Labels);

public record CardInDone([property: Key] string Id, string Title, IEnumerable<CardTask> Tasks, IEnumerable<CardLabel> Labels);

public class CardsInDoing : IProjectionFor<CardInDoing>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<CardInDoing> builder) => builder
        .VariantOf<Card>(card => card.Id)
        .EntersOn<CardEnteredDoing>()
        .Children(card => card.Tasks, tasks => tasks
            .IdentifiedBy(task => task.Id)
            .From<CardTaskAdded>(from => from
                .UsingKey(@event => @event.Task)
                .Set(task => task.Text).To(@event => @event.Text))
            .Join<CardTaskStarted>(join => join.Set(task => task.State).ToValue("started"))
            .RemovedWith<CardTaskRemoved>(removed => removed.UsingKey(@event => @event.Task)))
        .Children(card => card.Labels, labels => labels
            .IdentifiedBy(label => label.Name)
            .From<CardLabelled>(from => from.UsingKey(@event => @event.Label))
            .RemovedWith<CardUnlabelled>(removed => removed.UsingKey(@event => @event.Label)));
}

public class CardsInDone : IProjectionFor<CardInDone>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<CardInDone> builder) => builder
        .VariantOf<Card>(card => card.Id)
        .EntersOn<CardEnteredDone>()
        .Children(card => card.Tasks, tasks => tasks
            .IdentifiedBy(task => task.Id)
            .From<CardTaskAdded>(from => from
                .UsingKey(@event => @event.Task)
                .Set(task => task.Text).To(@event => @event.Text))
            .Join<CardTaskStarted>(join => join.Set(task => task.State).ToValue("started"))
            .RemovedWith<CardTaskRemoved>(removed => removed.UsingKey(@event => @event.Task)))
        .Children(card => card.Labels, labels => labels
            .IdentifiedBy(label => label.Name)
            .From<CardLabelled>(from => from.UsingKey(@event => @event.Label))
            .RemovedWith<CardUnlabelled>(removed => removed.UsingKey(@event => @event.Label)));
}
