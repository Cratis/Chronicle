// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_protected_content_cannot_be_released_for_forwarding : given.an_observer_with_subscription_and_schema_for_event_type
{
    const string Subject = "private-subject";
    const string ProtectedValue = "private-value";
    IEventStoreSubscriptionObserverSubscriber _forwarder;
    string _failureMessage;

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        _forwarder = Substitute.For<IEventStoreSubscriptionObserverSubscriber>();
        silo.AddProbe(_ => _forwarder);
    }

    void Establish()
    {
        _observer.SetSubscription(subscription with { SubscriberType = typeof(IEventStoreSubscriptionObserverSubscriber) });
        _eventCompliance.ReleaseStrict(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .ThrowsAsync(new SchemaMetadataActionFailed("release", "ssn", Subject, new EncryptionKeyFenceUnavailable(new InvalidOperationException(ProtectedValue))));
    }

    async Task Because()
    {
        var first = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL);
        var failing = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL);
        ((IDictionary<string, object?>)failing.Content)["ssn"] = ProtectedValue;
        await _observer.Handle("partition", [first, failing with { Context = failing.Context with { Subject = Subject } }]);
        _failureMessage = string.Join(' ', _failedPartitionsState.Partitions.Single().Attempts.Single().Messages);
    }

    [Fact]
    async Task should_not_deliver_any_event_to_the_subscriber() =>
        await _forwarder.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());

    [Fact] void should_record_the_type_in_the_partition_failure() => _failureMessage.Contains(nameof(EncryptionKeyFenceUnavailable)).ShouldBeTrue();
    [Fact] void should_not_record_the_subject_or_protected_value() => new[] { Subject, ProtectedValue }.Any(_failureMessage.Contains).ShouldBeFalse();
}
