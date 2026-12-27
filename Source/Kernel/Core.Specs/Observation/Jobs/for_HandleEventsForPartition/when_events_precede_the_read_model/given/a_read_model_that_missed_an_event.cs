// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_events_precede_the_read_model.given;

/// <summary>
/// The read model has counted event 15 only, and its position says 15. An earlier event of the partition was never delivered.
/// </summary>
public class a_read_model_that_missed_an_event : for_HandleEventsForPartition.given.a_reducer_partition_with_a_wrong_read_model
{
    protected static readonly EventSequenceNumber position_of_the_read_model = 15UL;

    async Task Establish()
    {
        var counted = new ExpandoObject();
        ((IDictionary<string, object?>)counted)["count"] = 1L;
        await _sink.ReplaceIsolated(Partition, counted, position_of_the_read_model);

        // A catch-up is delivered as live and belongs to no replay.
        _performState.EventObservationState = EventObservationState.None;
        _performState.ReplayEpoch = null;
        _performState.RebuildsReadModel = false;
    }

    /// <summary>
    /// Gets a value indicating whether the step reported the partition as failed, so that something still handles its events.
    /// </summary>
    protected bool PartitionStillHasWorkLeft =>
        _observer.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed));
}
