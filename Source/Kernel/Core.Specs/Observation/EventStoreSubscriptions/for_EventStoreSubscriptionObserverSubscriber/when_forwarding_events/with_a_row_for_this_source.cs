// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_row_for_this_source : given.a_subscriber_without_a_published_row
{
    int _historyReads;

    async Task Establish()
    {
        _history.Commit(_definition);
        await _history.Store.Save(_definition);
    }

    async Task Because()
    {
        _result = await Forward();
        _historyReads = _history.SystemSequenceReads;
    }

    [Fact] void should_forward_the_event_once() => AppendCalls().ShouldEqual(1);
    [Fact] void should_not_read_the_history() => _historyReads.ShouldEqual(0);
}
