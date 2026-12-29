// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// The retry of a bounded replay is delivered as a replay. Its deferral must keep the bound, so the next retry still stops there.
/// </summary>
public class and_a_retry_of_a_bounded_webhook_replay_defers : given.a_performing_job_step
{
    static readonly ReplayEpoch _epoch = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000017"));
    readonly Guid _token = Guid.NewGuid();
    PartitionDeferral _deferral;

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), new(43));
        _performState.EventObservationState = EventObservationState.Replay;
        _performState.ReplayEpoch = _epoch;
        _performState.RebuildsReadModel = false;
        _performState.RetriesFailedPartition = true;
        _performState.RecoveryToken = _token;
        _performState.EndEventSequenceNumber = 50UL;
        _eventCursor.Current.Returns([
            AppendedEvent.EmptyWithEventSequenceNumber(42),
            AppendedEvent.EmptyWithEventSequenceNumber(43)]);
        var subscriber = Substitute.For<IWebhookObserverSubscriber>();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(new ObserverSubscriberResult(ObserverSubscriberState.Deferred, new(42), [], string.Empty) { Deferral = _deferral });
        _jobStep.SetupForTesting(_observer, subscriber, "some-partition");
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_report_the_deferral_with_the_bound() => _observer.Received(1).PartitionDeferred(
        "some-partition",
        _deferral,
        null,
        null,
        Arg.Is<PartitionFailureContext>(context => context.ReplayEpoch == _epoch && context.ReplayUpTo == (EventSequenceNumber)50UL && context.RecoveryToken == _token));
}
