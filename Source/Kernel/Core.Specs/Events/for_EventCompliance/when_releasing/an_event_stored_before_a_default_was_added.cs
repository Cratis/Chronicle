// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing;

public class an_event_stored_before_a_default_was_added : given.all_dependencies
{
    static readonly JsonSchema _recorded = JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string"},"quantity":{"type":["integer","null"],"default":42}}}""");
    AppendedEvent _stored;
    AppendedEvent[] _batch;
    AppendedEvent _single;

    void Establish()
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["name"] = "order";
        _stored = new AppendedEvent(EventContext.Empty with { EventType = SomeEventType, Subject = null! }, content);
    }

    async Task Because()
    {
        _batch = await _compliance.Release(
            [_stored],
            new Dictionary<EventType, EventTypeSchema> { [SomeEventType] = new(SomeEventType, EventTypeOwner.Client, EventTypeSource.Code, _recorded) });
        _single = await _compliance.Release(_stored, _recorded);
    }

    [Fact] void should_release_the_recorded_default_to_a_batch_reader() => ((IDictionary<string, object?>)_batch[0].Content)["quantity"].ShouldEqual(42);
    [Fact] void should_project_the_recorded_default() => EventValueProviders.EventContent("quantity")(_single).ShouldEqual(42);
    [Fact] void should_release_the_recorded_default_to_a_single_event_reader() => ((IDictionary<string, object?>)_single.Content)["quantity"].ShouldEqual(42);
}
