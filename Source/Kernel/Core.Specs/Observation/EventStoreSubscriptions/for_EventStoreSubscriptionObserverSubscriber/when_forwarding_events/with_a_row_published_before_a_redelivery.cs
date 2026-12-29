// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_row_published_before_a_redelivery : given.a_subscriber_without_a_published_row
{
    void Establish() => _history.Commit(_definition);

    async Task Because()
    {
        await Forward();
        await _history.Store.Save(_definition);
        _result = await Forward();
    }

    [Fact] void should_append_both_times() => AppendCalls().ShouldEqual(2);
    [Fact] void should_append_with_the_same_key_both_times() => ForwardingKeys().Distinct().Count().ShouldEqual(1);
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
