// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_two_batches_after_a_removed_registration : given.a_subscriber_without_a_published_row
{
    void Establish()
    {
        _history.Commit(_definition);
        _history.Commit(_definition.Identifier, new EventStoreSubscriptionRemoved());
    }

    async Task Because()
    {
        await Forward();
        _result = await Forward();
    }

    [Fact] void should_not_forward() => AppendCalls().ShouldEqual(0);
    [Fact] void should_move_past_the_events() => _result.LastSuccessfulObservation.ShouldEqual(_events[^1].Context.SequenceNumber);
    [Fact] void should_read_the_history_of_the_subscription_only_once() => _history.HistoryReadScopes.Count(scope => scope == _definition.Identifier.Value).ShouldEqual(1);
}
