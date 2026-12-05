// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// Proves the step actually consults the observer's configured subscriber timeout - the knob existed for a long time
/// without anything ever reading it. The bounding itself is specified against
/// <see cref="ObserverSubscriberExtensions.OnNextWithin(IObserverSubscriber, TimeSpan, Key, IEnumerable{AppendedEvent}, ObserverSubscriberContext, CancellationToken)"/>; this is about the wiring.
/// </summary>
public class and_the_subscriber_does_not_answer_within_the_timeout : given.a_performing_job_step
{
    /// <summary>
    /// Slow on purpose - infinitely so - because the step giving up on it is the behavior under test.
    /// </summary>
    const string EventSourceMarker = "event-source-in-delivered-event";
    const ObserverType ObserverTypeMarker = ObserverType.Reducer;
    static readonly string _observerId = new('i', 300);
    static readonly string _eventStore = new('s', 300);
    static readonly string _namespace = new('n', 300);

    readonly TaskCompletionSource<ObserverSubscriberResult> _neverAnswers = new();

    void Establish()
    {
        _performState.ObserverKey = _performState.ObserverKey with { ObserverId = _observerId, EventStore = _eventStore, Namespace = _namespace };
        _performState.Partition = new string('p', 300);
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(first_event_sequence_number) with
        {
            Context = EventContext.Empty with { SequenceNumber = first_event_sequence_number, EventSourceId = EventSourceMarker }
        }]);
        _observer.GetInformation().Returns(new ObserverInformationSnapshot(ObserverDefinition.Empty with { Type = ObserverTypeMarker }, new(), true, DateTimeOffset.UnixEpoch));
        _observersConfig = new Observers { SubscriberTimeout = 1 };
        _jobStep.TransientRetryDelay = TimeSpan.Zero;
        _observerSubscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_neverAnswers.Task);
    }

    Catch<JobStepResult> _result;

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    void Destroy() => _neverAnswers.TrySetCanceled();

    [Fact] void should_not_report_the_partition_as_failed_yet() =>
        _observer.DidNotReceive().PartitionFailed(
            Arg.Any<Key>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            Arg.Any<FailureKind>());

    [Fact] void should_end_the_step_with_the_timeout_for_the_job_to_retry()
    {
        _result.TryGetResult(out var stepResult).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(stepResult, new System.Text.Json.JsonSerializerOptions(), out var failure).ShouldBeTrue();
        failure.Partition.ShouldEqual(_performState.Partition);
    }

    [Fact] void should_record_the_full_identity_separately_from_the_original_short_reason()
    {
        _result.TryGetResult(out var stepResult).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(stepResult, new System.Text.Json.JsonSerializerOptions(), out var failure).ShouldBeTrue();
        var messages = failure.Messages.ToArray();
        messages.Length.ShouldEqual(2);
        messages[0].ShouldEqual(new SubscriberCallTimedOut(TimeSpan.FromSeconds(1)).Message);
        Assert.DoesNotContain(_performState.Partition.ToString(), messages[0]);
        foreach (var identifier in new[] { _observerId, ObserverTypeMarker.ToString(), _eventStore, _namespace }) messages[1].ShouldContain(identifier);
        Assert.DoesNotContain(_performState.Partition.ToString(), messages[1]);
        Assert.DoesNotContain(EventSourceMarker, messages[1]);
    }

    [Fact] void should_omit_identity_from_the_configured_deadline_retry_and_step_timeout_reasons()
    {
        var warnings = WarningCapture.Warnings
            .Where(warning => warning.Event.Name == "RetryingAfterTimeout" || warning.Event.Name == "StepTimedOut")
            .ToArray();
        warnings.Select(warning => warning.Event.Name).ShouldEqual(new[] { "RetryingAfterTimeout", "StepTimedOut" });
        var reasons = warnings.Select(warning => (string)warning.Fields["Reason"]);
        var original = new SubscriberCallTimedOut(TimeSpan.FromSeconds(1));
        reasons.ShouldEqual(new[] { original.Message, original.Message });
        Assert.All(reasons, reason => Assert.DoesNotContain(_performState.Partition.ToString(), reason));
    }

    [Fact] async Task should_read_the_observer_type_once_for_both_delivery_attempts() => await _observer.Received(1).GetInformation();
}
