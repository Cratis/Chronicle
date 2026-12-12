// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_ProductionEventsInRehearsals.given;

/// <summary>
/// A batch from a live rehearsal's event log: a copy of production's event, an event of the rehearsal, and another copy.
/// </summary>
public class a_rehearsal_batch : Specification
{
    protected AppendedEvent[] _batch;

    void Establish() => _batch =
    [
        EventAt(4UL, BranchProvenance.ForMirror(20UL, DateTimeOffset.UnixEpoch)),
        EventAt(5UL, BranchProvenance.ForWatermark(20UL, DateTimeOffset.UnixEpoch)),
        EventAt(6UL, BranchProvenance.ForMirror(21UL, DateTimeOffset.UnixEpoch))
    ];

    protected static AppendedEvent EventAt(ulong sequenceNumber, Causation causation) => new(
        EventContext.From("store", "tenant-a~staging", new EventType("order-placed", EventTypeGeneration.First), EventSourceType.Default, "order-1", EventStreamType.All, EventStreamId.Default, sequenceNumber, CorrelationId.New()) with
        {
            Causation = [causation]
        },
        new ExpandoObject());
}
