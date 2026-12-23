// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_row_for_another_source_and_a_live_registration : given.a_subscriber_without_a_published_row
{
    int _historyReads;

    async Task Establish()
    {
        _history.Commit(_definition);
        await _history.Store.Save(_definition with { SourceEventStore = "other-source" });
    }

    async Task Because()
    {
        _result = await Forward();
        _historyReads = _history.SystemSequenceReads;
    }

    [Fact] void should_not_forward() => AppendCalls().ShouldEqual(0);
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_not_read_the_history() => _historyReads.ShouldEqual(0);
}
