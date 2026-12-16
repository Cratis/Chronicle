// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// Chronicle #4583: once a catch-up step reports a held-back range handled, the cleared ledger must be durable at once,
/// so a crash before the coalesced flush cannot reload the range and deliver an event that already succeeded.
/// A crash before the report instead keeps the range persisted, so it is redelivered and never skipped.
/// </summary>
public class and_a_held_back_delivery_is_reported_handled_before_the_next_flush : given.an_observer_with_skip_detection
{
    int _persistedBeforeReport;
    int _persistedAfterReport;

    void Establish()
    {
        PersistStartedPartitionCatchUps();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL };
    }

    async Task Because()
    {
        await _observer.RegisterCatchingUpPartitions(["B"]);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        _persistedBeforeReport = _stateStorage.State.HeldBackDeliveries?.Count() ?? 0;
        await _observer.ReportHandledEvents("B", new Dictionary<EventTypeId, EventCount> { [event_type.Id] = 1 }, JobStepId.New(), 10UL);
        _persistedAfterReport = _stateStorage.State.HeldBackDeliveries?.Count() ?? 0;
    }

    [Fact] void should_have_persisted_the_range_while_it_was_owed() => _persistedBeforeReport.ShouldEqual(1);
    [Fact] void should_persist_the_cleared_ledger_without_waiting_for_the_flush() => _persistedAfterReport.ShouldEqual(0);
}
