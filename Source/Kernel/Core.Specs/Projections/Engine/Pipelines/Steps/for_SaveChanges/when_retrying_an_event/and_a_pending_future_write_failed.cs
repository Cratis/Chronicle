// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_retrying_an_event;

public class and_a_pending_future_write_failed : given.a_retried_root_event
{
    long _count;
    IDictionary<string, object?>[] _children;

    async Task Because()
    {
        await Deliver(Event(_childAdded, 1, new { id = "child-1", name = "One", email = "one@example.com" }));
        _failNextPendingWrite = true;
        await DeliverUntilItSucceeds(Event(_rootCreated, 2, new { name = "Root" }));
        _count = await StoredCount();
        _children = await StoredChildren(_rootKey);
    }

    [Fact] void should_fail_the_first_delivery() => _failure.ShouldBeOfExactType<IOException>();
    [Fact] void should_have_saved_the_main_change_in_the_first_delivery() => _countAfterFailure.ShouldEqual(1L);
    [Fact] void should_count_the_event_once() => _count.ShouldEqual(1L);
    [Fact] void should_add_the_deferred_child_once() => _children.Length.ShouldEqual(1);
    [Fact] async Task should_remove_the_stored_future() => (await _futures.GetFutures()).ShouldBeEmpty();
}
