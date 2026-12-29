// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.when_processing_events_live;

public class and_one_of_two_waiting_children_cannot_be_projected : given.deferred_child_events
{
    IDictionary<string, object?>[] _children;
    ulong[] _waiting;
    ulong[] _waitingAfterNextEvent;

    protected override IReadOnlyDictionary<PropertyPath, string> ChildAddedProperties =>
        new Dictionary<PropertyPath, string> { ["amount"] = $"{WellKnownExpressions.Add}(amount)" };

    async Task Because()
    {
        await Process(Event(_childAdded, 1, new { id = "without-amount", amount = (decimal?)null }));
        await Process(Event(_childAdded, 2, new { id = "with-amount", amount = (decimal?)5 }));
        var context = await Process(Event(_rootCreated, 3, new { name = "Root" }));
        _children = await StoredChildren(context.Key);
        _waiting = await Waiting();

        await Process(Event(_rootCreated, 4, new { name = "Renamed" }));
        _waitingAfterNextEvent = await Waiting();
    }

    [Fact] void should_add_only_the_child_that_can_be_projected() => _children.Select(child => child["id"]).ShouldContainOnly("with-amount");
    [Fact] void should_map_the_properties_of_that_child() => _children.Select(child => child["amount"]).ShouldContainOnly(5m);
    [Fact] void should_keep_the_other_child_waiting() => _waiting.ShouldContainOnly(1UL);
    [Fact] void should_keep_it_waiting_after_the_next_event() => _waitingAfterNextEvent.ShouldContainOnly(1UL);

    async Task<ulong[]> Waiting() => (await _futures.GetFutures()).Select(future => future.Event.Context.SequenceNumber.Value).ToArray();
}
