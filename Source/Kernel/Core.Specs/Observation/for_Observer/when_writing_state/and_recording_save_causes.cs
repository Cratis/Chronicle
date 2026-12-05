// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.for_Observer.when_writing_state;

[PerFactSpecificationLifecycle]
public class and_recording_save_causes : given.an_observer_with_a_page_subscriber
{
    readonly given.observer_state_write_measurements _measurements = new();

    public and_recording_save_causes() => _silo.Options.StorageFactory = type => type == typeof(ObserverState)
        ? new given.provider_backed_observer_state_storage(
            new ObserverStateGrainStorageProvider(
                _storage,
                NullLogger<ObserverStateGrainStorageProvider>.Instance,
                _measurements.CreateMetricSet()),
            _observerKey)
        : null!;

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, StatePersistenceBatchInterval = 2 };

    void Establish() => _eventSequence.GetTailSequenceNumber().Returns(EventSequenceNumber.Unavailable);

    void Destroy() => _measurements.Dispose();

    [Theory]
    [InlineData("threshold")]
    [InlineData("watchdog")]
    [InlineData("deactivation")]
    public async Task should_count_debounced_progress_when_saved(string trigger)
    {
        await _measurements.Capture(async () =>
        {
            await _observer.Handle("A", [AppendedEvent.EmptyWithEventSequenceNumber(10UL)]);
            switch (trigger)
            {
                case "threshold":
                    await _observer.Handle("A", [AppendedEvent.EmptyWithEventSequenceNumber(11UL)]);
                    break;
                case "watchdog":
                    await _observer.RunWatchdogAsync();
                    break;
                case "deactivation":
                    await _observer.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.ShuttingDown, string.Empty), CancellationToken.None);
                    break;
            }
        });

        _measurements.SnapshotCauses.ShouldEqual<string>("debounced_progress");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_distinguish_live_delivery_markers_from_the_settlement(bool page)
    {
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [(Key)"A"] = ObserverSubscriberResult.Ok(10UL),
                [(Key)"B"] = ObserverSubscriberResult.Ok(11UL)
            }));
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(10UL));

        await _measurements.Capture(() => page
            ? _observer.HandlePage([new((Key)"A", [EventAt(10UL)]), new((Key)"B", [EventAt(11UL)])])
            : _observer.Handle("A", [EventAt(10UL)]));

        _measurements.SnapshotCauses.ShouldEqual<string>(page
            ? new[] { "in_flight_marker", "in_flight_marker", "after_handling", "in_flight_marker", "after_handling" }
            : new[] { "in_flight_marker", "after_handling" });
    }

    [Fact]
    public async Task should_count_an_untagged_save_as_other()
    {
        await _measurements.Capture(() => _observer.SetHandledStats(10UL));

        _measurements.SnapshotCauses.ShouldEqual<string>("other");
    }

    [Fact]
    public async Task should_count_a_successful_save_even_if_the_continuation_is_invalidated()
    {
        _eventStoreNamespaceStorage.Observers.Save(Arg.Any<ObserverState>(), Arg.Any<EventSequenceId>(), Arg.Any<ObserverStateRevision>()).Returns(_ =>
        {
            _observer.Dispose();
            return ObserverStateSaveResult.Saved(ObserverStateRevision.New());
        });
        await _measurements.Capture(() => _observer.SetHandledStats(10UL));

        _measurements.SnapshotCauses.ShouldEqual<string>("other");
    }
}
