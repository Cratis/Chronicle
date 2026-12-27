// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_only_a_registration_naming_the_source_in_another_casing : given.a_subscriber_to_a_source_registered_under_another_casing
{
    void Establish() => _history.Commit(_definition);

    async Task Because()
    {
        await Forward();
        _result = await Forward();
    }

    [Fact] void should_forward_every_delivery() => AppendCalls().ShouldEqual(2);
    [Fact] void should_only_read_full_history_once_while_the_tail_is_unchanged() =>
        _history.HistoryReadScopes.Count(scope => scope == _definition.Identifier.Value).ShouldEqual(1);
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
