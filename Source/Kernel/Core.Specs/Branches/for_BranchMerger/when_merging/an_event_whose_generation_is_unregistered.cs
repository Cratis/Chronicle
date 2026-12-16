// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class an_event_whose_generation_is_unregistered : given.a_branch_merger
{
    void Establish()
    {
        var @event = EventFor("order-1", 0, Watermark(4));
        ((IDictionary<string, object?>)@event.Content)["name"] = "stored-value";
        _rehearsalEvents.Add(@event);
        var type = @event.Context.EventType;
        _eventTypes.GetFor(type.Id, type.Generation)
            .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType(EventStore, type.Id, type.Generation)));
    }

    async Task Because() => await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_forward_the_stored_content_unchanged() => _appended.Single().Single().Content["name"]!.GetValue<string>().ShouldEqual("stored-value");
}
