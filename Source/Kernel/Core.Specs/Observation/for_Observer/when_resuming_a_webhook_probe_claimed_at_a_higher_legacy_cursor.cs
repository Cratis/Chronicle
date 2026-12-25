// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Webhooks;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_resuming_a_webhook_probe_claimed_at_a_higher_legacy_cursor : given.a_webhook_ready_to_probe
{
    async Task Establish()
    {
        var failure = _failedPartitionsState.Partitions.Single();
        failure.RecoveryCursor = new(84UL, FailedPartitionRecoveryMode.Live, null);
        failure.RetryStart = new(84UL, Guid.NewGuid());
        _cursor.Current.Returns([AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber("Event1", 84UL)]);
        _webhook.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(ObserverSubscriberResult.Ok(84UL), ObserverSubscriberResult.Ok(42UL));
        _observerHandledCountsStorage.SetForRecovery(_observerId, "partition", Arg.Any<IReadOnlyDictionary<EventTypeId, EventCount>>())
            .Returns(Task.FromException(new InvalidOperationException("Local storage unavailable")), Task.CompletedTask);
        await Tick();

        // Load the successful checkpoint as if it had been written before RetryStart was persisted.
        failure.RetryStart = null;
        _cursor.Current.Returns([_event]);
        var clock = _observer.ProbeTimeProvider;
        await Crash();
        _observer.ProbeTimeProvider = clock;
        _silo.AddProbe<IWebhookObserverSubscriber>(_ => _webhook);
        await _observer.ReconcileSubscription<IWebhookObserverSubscriber>(ObserverType.External, ["Event1", "Event2"], SiloAddress.Zero, false);
        _eventSequenceStorage.ClearReceivedCalls();
        _webhook.ClearReceivedCalls();
    }

    Task Because() => Tick();

    [Fact]
    Task should_read_from_the_lower_start() => _eventSequenceStorage.Received(1).GetEventsWithLimit(42UL, Arg.Any<int>(), eventSourceId: "partition", eventTypes: Arg.Any<IEnumerable<EventType>>());

    [Fact]
    Task should_deliver_the_earlier_event() => _webhook.Received(1).OnNext(Arg.Any<Key>(), Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == (EventSequenceNumber)42UL), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>());

    [Fact]
    void should_resume_recovery_after_the_earlier_event() => _failedPartitionsState.Partitions.Single().EffectiveRetryStart.ShouldEqual((EventSequenceNumber)43UL);
}
