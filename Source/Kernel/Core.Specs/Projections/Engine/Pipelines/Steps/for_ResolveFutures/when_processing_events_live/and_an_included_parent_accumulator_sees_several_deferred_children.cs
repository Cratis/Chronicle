// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.when_processing_events_live;

public class and_an_included_parent_accumulator_sees_several_deferred_children : given.deferred_child_events
{
    IDictionary<string, object?> _root;

    protected override FromEveryDefinition RootEveryEvent => new(new Dictionary<PropertyPath, string> { ["count"] = "$count" }, true);

    async Task Because()
    {
        await Process(Event(_childAdded, 1, new { id = "child-1", name = "One", email = "one@example.com" }));
        await Process(Event(_childAdded, 2, new { id = "child-2", name = "Two", email = "two@example.com" }));
        await Process(Event(_emailChanged, 3, new { id = "child-1", email = "changed@example.com" }));
        var context = await Process(Event(_rootCreated, 4, new { name = "Root" }));
        _root = (IDictionary<string, object?>)(await _sink.FindOrDefault(context.Key))!;
    }

    [Fact] void should_count_every_deferred_child_event_once() => ((long)(_root["count"] ?? 0L)).ShouldEqual(4L);
}
