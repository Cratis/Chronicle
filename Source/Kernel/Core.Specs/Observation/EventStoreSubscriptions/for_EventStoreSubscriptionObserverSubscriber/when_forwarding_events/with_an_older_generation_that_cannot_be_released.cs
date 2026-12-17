// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_an_older_generation_that_cannot_be_released : given.a_pinned_subscriber
{
    void Establish()
    {
        var failing = _events[0];
        var prefix = CreateEvent(42UL, "event-type-1");
        _events = [prefix, failing with { Context = failing.Context with { SequenceNumber = 43UL, EventSourceId = "failing-source" } }];
        StoreEvents();
        _metadata.ReleaseStrict(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), _schema, Arg.Any<string>(), Arg.Any<JsonObject>())
            .ThrowsAsync(new MissingEncryptionKey("private-subject"));
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_fail_the_batch() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_acknowledge_only_the_successful_prefix() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_append_only_the_prefix_once() => ForwardedEvents().Single().EventSourceId.ShouldEqual((EventSourceId)"source-1");
    [Fact] void should_not_append_a_batch_containing_the_failed_event() => BatchAppendCalls().ShouldEqual(0);
}
