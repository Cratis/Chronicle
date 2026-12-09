// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class a_new_item : given.a_capturer
{
    void Establish() => _sourceItems.Add(Item("active"));

    async Task Because() => await Start();

    [Fact] void should_append_one_event_for_the_item() => _appends.Single().Events.Single().EventSourceId.Value.ShouldEqual(ItemKey);
    [Fact] void should_supply_an_idempotency_key() => _appends.Single().Keys.Single().ShouldNotBeNull();
    [Fact] void should_save_the_item_as_the_baseline() => ObservedStatus(Baseline).ShouldEqual("active");
    [Fact] void should_clear_the_pending_cycle() => _observations[PendingId].Items.Count.ShouldEqual(0);
}
