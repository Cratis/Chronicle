// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_a_bounded_page_uses_pinned_delivery : given.a_header_event_history
{
    readonly List<ulong> _released = [];

    protected override EventGenerationDelivery Delivery => EventGenerationDelivery.Pinned;

    void Establish()
    {
        _eventSequenceStorage.GetTailSequenceNumber().Returns(_stored[^1].Context.SequenceNumber);
        _eventCompliance.Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(call => Task.FromResult(call.Arg<IEnumerable<AppendedEvent>>().Select(@event =>
            {
                _released.Add(@event.Context.SequenceNumber);
                var content = new ExpandoObject();
                ((IDictionary<string, object?>)content)["name"] = "released";
                return @event with { Content = content };
            }).ToArray()));
    }

    async Task Because() => _result = await Snapshots(nameof(ReadModelSnapshotGrouping.Event), from: 13, limit: 1);

    [Fact] void should_display_the_released_event() => JsonElement.Parse(_result.Single().Events.Single().Content).GetProperty("name").GetString().ShouldEqual("released");
    [Fact] void should_only_release_the_emitted_event() => _released.ShouldEqual<ulong>([13]);
}
