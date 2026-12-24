// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_registration_added_again_between_two_batches : given.a_subscriber_without_a_published_row
{
    int _appendsWhileRemoved;

    void Establish()
    {
        _history.Commit(_definition);
        _history.Commit(_definition.Identifier, new EventStoreSubscriptionRemoved());
    }

    async Task Because()
    {
        await Forward();
        _appendsWhileRemoved = AppendCalls();
        _history.Commit(_definition);
        _result = await Forward();
    }

    [Fact] void should_not_forward_while_removed() => _appendsWhileRemoved.ShouldEqual(0);
    [Fact] void should_forward_after_the_registration_is_added_again() => AppendCalls().ShouldEqual(1);
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
