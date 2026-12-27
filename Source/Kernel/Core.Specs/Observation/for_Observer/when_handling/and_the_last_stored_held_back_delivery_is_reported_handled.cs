// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The last outstanding held-back delivery is cleared from the snapshot as soon as it is reported handled.
/// </summary>
public class and_the_last_stored_held_back_delivery_is_reported_handled : given.an_observer_with_subscription_for_specific_event_type
{
    bool _floorIsReached = true;

    /// <inheritdoc/>
    protected override bool HeldBackFloorIsReached => _floorIsReached;

    /// <inheritdoc/>
    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 600 };

    async Task Establish()
    {
        await _observer.RegisterCatchingUpPartitions(["B"]);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        _floorIsReached = false;
    }

    async Task Because() =>
        await _observer.ReportHandledEvents("B", new Dictionary<EventTypeId, EventCount> { [event_type.Id] = 1 }, JobStepId.New(), 10UL);

    [Fact] void should_persist_an_empty_list_without_waiting_for_the_counts_flush() =>
        (_stateStorage.State.HeldBackDeliveries?.Count() ?? -1).ShouldEqual(0);
}
