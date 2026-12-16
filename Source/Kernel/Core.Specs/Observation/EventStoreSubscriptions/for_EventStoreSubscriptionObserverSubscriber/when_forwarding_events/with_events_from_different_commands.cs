// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

/// <summary>
/// Each forwarded event keeps its own correlation, so events with different ones are never merged into one batch.
/// </summary>
public class with_events_from_different_commands : given.a_subscriber_with_events
{
    async Task Because() => await Forward();

    [Fact] void should_not_append_a_batch() => BatchAppendCalls().ShouldEqual(0);
    [Fact] void should_append_each_event_on_its_own() => AppendCalls().ShouldEqual(3);
}
