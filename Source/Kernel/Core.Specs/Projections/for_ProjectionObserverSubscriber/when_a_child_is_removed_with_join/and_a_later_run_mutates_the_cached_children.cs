// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_child_is_removed_with_join;

public class and_a_later_run_mutates_the_cached_children : given.a_run_with_affected_parents
{
    readonly List<string> _children = ["removed-group", "remaining-group"];
    readonly List<ReadModelChangeNotification> _notifications = [];
    AppendedEvent _change;

    protected override IReadOnlyList<(Key Key, ExpandoObject State)> CurrentParents() => [(_firstParent, _firstParentState)];

    void Establish()
    {
        _notifier.HasSubscribers().Returns(false);
        ((IDictionary<string, object?>)_firstParentState)["groups"] = _children;
        _change = _event with { Context = _event.Context with { EventSourceId = "user-1" } };
        _event = _event with { Context = _event.Context with { EventSourceId = "the-removed-group", SequenceNumber = _event.Context.SequenceNumber + 1 } };
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.HasChanges.Returns(true);
        changeset.CurrentState.Returns(_firstParentState);
        _cachedPipeline.Handle(_change).Returns(new ProjectionEventContext(_firstParent, _change, changeset, ProjectionOperationType.From, false));
        _cachedPipeline.Handle(_event).Returns(_ =>
        {
            _children.RemoveAt(0);
            var context = new ProjectionEventContext("the-removed-group", _event, _changeset, ProjectionOperationType.Join | ProjectionOperationType.Remove, false);
            context.AddAffectedParentKeys([_firstParent]);
            return context;
        });
        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>()).Returns(call =>
        {
            var values = (IDictionary<string, object?>)call.Arg<ExpandoObject>();
            return values.TryGetValue("groups", out var groups) && groups is List<string> children
                ? new JsonObject { ["groups"] = new JsonArray(children.Select(child => (JsonNode?)JsonValue.Create(child)).ToArray()) }
                : new JsonObject();
        });
        _notifier.NotifyMany(_key.Namespace, Arg.Any<IReadOnlyList<ReadModelChangeNotification>>()).Returns(call =>
        {
            _notifications.AddRange(call.Arg<IReadOnlyList<ReadModelChangeNotification>>());
            return Task.CompletedTask;
        });
    }

    async Task Because()
    {
        await _subscriber.OnNextPage([_change, _event], new(null));
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_keep_the_earlier_notification_as_it_was_written() => GroupsAt(_change).ShouldEqual(["removed-group", "remaining-group"]);
    [Fact] void should_publish_the_final_parent_after_removal() => GroupsAt(_event).ShouldEqual(["remaining-group"]);

    IEnumerable<string> GroupsAt(AppendedEvent @event) => _notifications
        .Single(_ => _.ReadModelKey == (ReadModelKey)"user-1" && _.Change.EventSequenceNumber == @event.Context.SequenceNumber)
        .ReadModel["groups"].AsArray().Select(_ => _.GetValue<string>());
}
