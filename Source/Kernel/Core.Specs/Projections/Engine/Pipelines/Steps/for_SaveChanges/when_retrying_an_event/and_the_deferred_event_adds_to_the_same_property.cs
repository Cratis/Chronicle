// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_retrying_an_event;

public class and_the_deferred_event_adds_to_the_same_property : given.a_retried_root_event
{
    long _count;

    protected override bool CountChildEvents => true;

    async Task Because()
    {
        await Deliver(Event(_childAdded, 1, new { id = "child-1", name = "One", email = "one@example.com" }));
        _failNextPendingWrite = true;
        await DeliverUntilItSucceeds(Event(_rootCreated, 2, new { name = "Root" }));
        _count = await StoredCount();
    }

    [Fact] void should_fail_the_first_delivery() => _failure.ShouldBeOfExactType<IOException>();
    [Fact] void should_have_saved_the_main_change_in_the_first_delivery() => _countAfterFailure.ShouldEqual(1L);
    [Fact] void should_count_each_event_once() => _count.ShouldEqual(2L);
}
