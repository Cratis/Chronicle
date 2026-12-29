// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_one_partition_at_a_time.given;

/// <summary>
/// A catch-up with a step for each of two partitions. The first partition's step is done when an event is appended to each of
/// them, and the queue delivers neither. The second partition's step then runs.
/// </summary>
public class an_observer_with_a_step_that_finished_early : Cratis.Chronicle.Observation.for_Observer.given.an_observer_that_runs_its_catch_ups
{
    protected static readonly EventSequenceNumber _undelivered = 10UL;
    protected static readonly EventSequenceNumber _lastEvent = 12UL;

    protected Task ReportUndeliveredAsDiscarded() =>
        _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery(partition, _undelivered, _undelivered)]);

    protected Task RunTheOtherStep() => RunStepOf(other_partition);

    async Task Establish()
    {
        _events.Append(8, other_partition.Value.ToString()!);
        _events.Append(9, partition.Value.ToString()!);
        ObserverHasMovedTo(8);
        await _observer.CatchUp();
        await PrepareStartedCatchUp();
        await RunStepOf(partition);

        _events.Append(_undelivered.Value, partition.Value.ToString()!);
        _events.Append(_lastEvent.Value, other_partition.Value.ToString()!);
    }
}
