// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// Chronicle #4583: a report whose state save failed is sent again by the step. The retry must save the cleared ledger again,
/// not treat it as already acknowledged; otherwise a crash restores the stale range and the clear was never durable.
/// </summary>
public class and_saving_the_cleared_held_back_ledger_fails_once : given.an_observer_with_skip_detection
{
    readonly given.faultable_observer_state_storage _faultable = new();
    Exception _firstAttempt;
    int _writesDuringReports;
    JobStepId _step;

    public and_saving_the_cleared_held_back_ledger_fails_once() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    void Establish()
    {
        PersistStartedPartitionCatchUps();
        _faultable.State = _faultable.State with { NextEventSequenceNumber = 5UL };
        _step = JobStepId.New();
    }

    async Task Because()
    {
        await _observer.RegisterCatchingUpPartitions(["B"]);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        var before = _faultable.Stats.Writes;
        _faultable.FailNextWrite(new InvalidOperationException("storage unavailable"));
        var counts = new Dictionary<EventTypeId, EventCount> { [event_type.Id] = 1 };
        _firstAttempt = await Catch.Exception(() => _observer.ReportHandledEvents("B", counts, _step, 10UL));
        await _observer.ReportHandledEvents("B", counts, _step, 10UL);
        _writesDuringReports = _faultable.Stats.Writes - before;
    }

    [Fact] void should_fail_the_first_report() => _firstAttempt.ShouldNotBeNull();
    [Fact] void should_save_the_cleared_ledger_on_the_retry() => (_writesDuringReports >= 1).ShouldBeTrue();
}
