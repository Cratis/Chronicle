// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_events;

public class and_the_write_was_superseded : given.a_pinned_subscriber
{
    ObserverSubscriberResult _result;

    void Establish()
    {
        _event = _event with { Context = _event.Context with { EventType = _pin } };
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.HasChanges.Returns(true);
        changeset.CurrentState.Returns(new ExpandoObject());
        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>()).Returns(new JsonObject());
        var context = new ProjectionEventContext("the-partition", _event, changeset, ProjectionOperationType.From, false);
        context.MarkSuperseded();
        _cachedPipeline.Handle(_event).Returns(context);
    }

    async Task Because() => _result = await _subscriber.OnNext("the-partition", [_event], new(null));

    [Fact] void should_advance_the_observed_position() => _result.LastSuccessfulObservation.ShouldEqual(_event.Context.SequenceNumber);

    [Fact] async Task should_not_publish_the_rejected_state() =>
        await _notifier.DidNotReceiveWithAnyArgs().Notify(default!, default!, default!, default!);
}
