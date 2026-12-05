// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_definition_for_another_source : given.a_pinned_subscriber
{
    void Establish() => _definition = _definition with { SourceEventStore = "other-source" };

    async Task Because() => _result = await Forward();

    [Fact] void should_not_forward_under_another_sources_definition() => AppendCalls().ShouldEqual(0);
    [Fact] void should_acknowledge_the_skipped_events() => _result.LastSuccessfulObservation.ShouldEqual(_events[^1].Context.SequenceNumber);
}
