// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_an_older_generation_that_cannot_be_released : given.a_pinned_subscriber
{
    const string Subject = "private-subject";
    const string ProtectedValue = "private-value";

    void Establish()
    {
        var failing = _events[0];
        var prefix = CreateEvent(42UL, "event-type-1");
        _events = [prefix, failing with { Context = failing.Context with { SequenceNumber = 43UL, EventSourceId = "failing-source", Subject = Subject } }];
        StoreEvents();
        _metadata.ReleaseStrict(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), _schema, Arg.Any<string>(), Arg.Any<JsonObject>())
            .ThrowsAsync(new SchemaMetadataActionFailed("release", "message", Subject, new EncryptionKeyFenceUnavailable(new AggregateException(new InvalidOperationException(ProtectedValue), new FormatException(Subject)))));
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_fail_the_batch() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_acknowledge_only_the_successful_prefix() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_append_only_the_prefix_once() => ForwardedEvents().Single().EventSourceId.ShouldEqual((EventSourceId)"source-1");
    [Fact] void should_not_append_a_batch_containing_the_failed_event() => BatchAppendCalls().ShouldEqual(0);
    [Fact] void should_name_the_cause_type_in_the_failure() => string.Join(' ', _result.ExceptionMessages).ShouldContain(nameof(EncryptionKeyFenceUnavailable));
    [Fact] void should_name_every_aggregated_cause_type_in_the_failure() => new[] { nameof(InvalidOperationException), nameof(FormatException) }.All(string.Join(' ', _result.ExceptionMessages).Contains).ShouldBeTrue();
    [Fact] void should_not_carry_the_subject_or_protected_value_in_the_failure() => new[] { Subject, ProtectedValue }.Any(string.Join(' ', _result.ExceptionMessages).Contains).ShouldBeFalse();
}
