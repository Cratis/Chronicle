// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_redaction_at_the_same_registration_tail : given.a_subscriber_to_a_source_registered_under_another_casing
{
    EventSequenceNumber _registration;

    void Establish() => _registration = _history.Commit(_definition);

    async Task Because()
    {
        await Forward();
        _history.Redact(_registration);
        await Forward();
    }

    [Fact] void should_not_forward_after_the_registration_is_redacted() => AppendCalls().ShouldEqual(1);
}
