// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_row_for_another_source_and_a_registration_committed_between_two_batches : given.a_subscriber_without_a_published_row
{
    int _appendsBeforeTheRegistration;

    async Task Establish()
    {
        var elsewhere = _definition with { SourceEventStore = "other-source" };
        _history.Commit(elsewhere);
        await _history.Store.Save(elsewhere);
    }

    async Task Because()
    {
        await Forward();
        _appendsBeforeTheRegistration = AppendCalls();
        _history.Commit(_definition);
        _result = await Forward();
    }

    [Fact] void should_not_forward_before_the_registration() => _appendsBeforeTheRegistration.ShouldEqual(0);
    [Fact] void should_forward_after_the_registration() => AppendCalls().ShouldEqual(1);
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
