// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A shutdown save must retain a previously stored held-back delivery even when the release check no longer passes.
/// </summary>
public class and_the_observer_shuts_down_with_a_stored_held_back_delivery : given.an_observer_debouncing_progress_persistence
{
    bool _floorIsReached = true;

    /// <inheritdoc/>
    protected override bool HeldBackFloorIsReached => _floorIsReached;

    async Task Establish()
    {
        await _observer.RegisterCatchingUpPartitions(["B"]);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        await _observer.Handle("A", [AppendedEvent.EmptyWithEventSequenceNumber(0UL)]);
        await _observer.Handle("A", [AppendedEvent.EmptyWithEventSequenceNumber(1UL)]);
        _floorIsReached = false;
    }

    async Task Because() => await _observer.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.ShuttingDown, string.Empty), CancellationToken.None);

    [Fact]
    void should_keep_the_range_in_the_shutdown_save()
    {
        (EventSequenceNumber, HeldBackPartition?) expected = (2UL, new HeldBackPartition("B", 10UL, 10UL));
        (_stateStorage.State.NextEventSequenceNumber, _stateStorage.State.HeldBackDeliveries?.Single()).ShouldEqual(expected);
    }
}
