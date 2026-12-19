// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Monads;
using NSubstitute.ExceptionExtensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_protected_content_cannot_be_released_for_forwarding : given.a_performing_job_step
{
    const string Subject = "private-subject";
    const string ProtectedValue = "private-value";
    IEventStoreSubscriptionObserverSubscriber _forwarder;
    string _failureMessage;
    Catch<JobStepResult> _result;

    async Task Establish()
    {
        var subscription = (await _observer.GetSubscription()) with { SubscriberType = typeof(IEventStoreSubscriptionObserverSubscriber) };
        _observer.GetSubscription().Returns(subscription);
        _forwarder = Substitute.For<IEventStoreSubscriptionObserverSubscriber>();
        _silo.AddProbe(_ => _forwarder);
        _jobStep.SetupForTesting(_observer, _forwarder, "some-partition", subscription);
        var first = AppendedEvent.EmptyWithEventSequenceNumber(first_event_sequence_number);
        var failing = AppendedEvent.EmptyWithEventSequenceNumber(first_event_sequence_number.Next());
        ((IDictionary<string, object?>)failing.Content)["name"] = ProtectedValue;
        _eventCursor.Current.Returns([first, failing with { Context = failing.Context with { Subject = Subject } }]);
        _eventCompliance.ReleaseStrict(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .ThrowsAsync(new SchemaMetadataActionFailed("release", "name", Subject, new EncryptionKeyFenceUnavailable(new InvalidOperationException(ProtectedValue))));
        _observer.PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>(), Arg.Any<WebhookDeliveryFailurePolicy>())
            .Returns(call =>
            {
                _failureMessage = string.Join(' ', call.Arg<IEnumerable<string>>());
                return Task.CompletedTask;
            });
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact]
    async Task should_not_deliver_any_event_to_the_subscriber() =>
        await _forwarder.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());

    [Fact] void should_fail_the_step() => _result.Match(result => result.TryGetError(out var error) && !error.Cancelled, _ => false).ShouldBeTrue();
    [Fact] void should_report_the_partition_failure_by_exception_type() => _failureMessage.Contains(nameof(EncryptionKeyFenceUnavailable)).ShouldBeTrue();
    [Fact] void should_not_report_the_subject_or_protected_value() => new[] { Subject, ProtectedValue }.Any(_failureMessage.Contains).ShouldBeFalse();
}
