// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

public class a_first_event_copying_an_instance_retried_after_a_lost_acknowledgement : given.a_live_rehearsal_over_production
{
    AppendedEvent _first;
    object? _countAfterRetry;

    async Task Establish()
    {
        _first = RehearsalEvent(0UL, SeededAt);
        await Increment(_first);
    }

    async Task Because()
    {
        await Increment(_first);
        _countAfterRetry = Row(_own, "a")!["count"];
        await Increment(RehearsalEvent(1UL, SeededAt));
    }

    [Fact] void should_count_the_first_event_only_once() => _countAfterRetry.ShouldEqual(1);
    [Fact] void should_count_the_later_event() => Row(_own, "a")!["count"].ShouldEqual(2);
    [Fact] void should_copy_the_instance_from_production() => Row(_own, "a")!["customerId"].ShouldEqual("first");

    async Task Increment(AppendedEvent @event)
    {
        var initial = await ReadForWrite("a");
        var count = initial is not null && ((IDictionary<string, object?>)initial).TryGetValue("count", out var value) && value is int current ? current : 0;
        var change = Set(initial, "count", count + 1);
        await _overlay.ApplyChanges(KeyFor("a"), ChangesetFor(@event, initial, change), @event.Context.SequenceNumber, SinkWriteMode.ExactlyOnce);
    }
}
