// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_events;

public class and_only_one_write_applied : given.a_pinned_subscriber
{
    AppendedEvent _applied;
    AppendedEvent _last;
    JsonObject _appliedModel;

    void Establish()
    {
        _event = _event with { Context = _event.Context with { EventType = _pin } };
        _applied = _event with { Context = _event.Context with { SequenceNumber = 43UL } };
        _last = _event with { Context = _event.Context with { SequenceNumber = 44UL } };
        RegisterState(_event, "Rejected first", superseded: true);
        _appliedModel = RegisterState(_applied, "Applied", superseded: false);
        RegisterState(_last, "Rejected last", superseded: true);
    }

    async Task Because() => await _subscriber.OnNext("the-partition", [_event, _applied, _last], new(null));

    [Fact] async Task should_publish_the_applied_state() =>
        await _notifier.Received(1).Notify(_key.Namespace, "the-partition", _appliedModel, Arg.Any<ReadModelChangeContext>());

    JsonObject RegisterState(AppendedEvent @event, string name, bool superseded)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["name"] = name;
        var model = new JsonObject { ["name"] = name };
        _expandoObjectConverter.ToJsonObject(state, Arg.Any<JsonSchema>()).Returns(model);
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.HasChanges.Returns(true);
        changeset.CurrentState.Returns(state);
        var context = new ProjectionEventContext("the-partition", @event, changeset, ProjectionOperationType.From, false);
        if (superseded)
        {
            context.MarkSuperseded();
        }

        _cachedPipeline.Handle(@event).Returns(context);
        return model;
    }
}
