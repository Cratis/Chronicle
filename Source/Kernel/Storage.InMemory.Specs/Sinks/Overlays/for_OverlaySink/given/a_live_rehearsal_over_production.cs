// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.given;

/// <summary>
/// The overlay of the live rehearsal Staging over production's orders, which production last changed at
/// <see cref="an_overlay_over_an_origin.SeededAt"/>. The rehearsal's event log numbers its own events and the copies of
/// production's events in one sequence.
/// </summary>
public class a_live_rehearsal_over_production : an_overlay_over_an_origin
{
    async Task Establish()
    {
        _overlay = new(_own, _origin, _tombstones, live: true);
        foreach (var row in new[] { "a", "b" })
        {
            var initial = await _origin.FindOrDefault(KeyFor(row));
            await _origin.ApplyChanges(KeyFor(row), Changeset(initial, Set(initial, WellKnownProperties.LastHandledEventSequenceNumber, SeededAt)), SeededAt);
        }
    }

    /// <summary>
    /// An event of the rehearsal, appended when production's tail was <paramref name="watermark"/>.
    /// </summary>
    /// <param name="position">The position in the rehearsal's event log.</param>
    /// <param name="watermark">Production's tail when it was appended.</param>
    /// <returns>The event.</returns>
    protected static AppendedEvent RehearsalEvent(ulong position, ulong watermark) => EventAt(position, BranchProvenance.ForWatermark(watermark, DateTimeOffset.UnixEpoch));

    /// <summary>
    /// The copy of production's event <paramref name="originSequenceNumber"/> in the rehearsal's event log.
    /// </summary>
    /// <param name="position">The position in the rehearsal's event log.</param>
    /// <param name="originSequenceNumber">The sequence number the event has in production.</param>
    /// <returns>The event.</returns>
    protected static AppendedEvent ProductionEvent(ulong position, ulong originSequenceNumber) => EventAt(position, BranchProvenance.ForMirror(originSequenceNumber, DateTimeOffset.UnixEpoch));

    protected static IChangeset<AppendedEvent, ExpandoObject> ChangesetFor(AppendedEvent incoming, ExpandoObject? initial, params Change[] changes)
    {
        var changeset = Changeset(initial, changes);
        changeset.Incoming.Returns(incoming);
        return changeset;
    }

    protected async Task Apply(string row, AppendedEvent @event, params Change[] changes)
    {
        // The projection reads the state it changes through the overlay, as the pipeline does.
        var initial = await ReadForWrite(row);
        await _overlay.ApplyChanges(KeyFor(row), ChangesetFor(@event, initial, changes), @event.Context.SequenceNumber, SinkWriteMode.OnlyWhenAdvancingWatermark);
    }

    static AppendedEvent EventAt(ulong position, Causation causation) => new(
        EventContext.From("store", "tenant-a~staging", new EventType("order-changed", EventTypeGeneration.First), EventSourceType.Default, "a", EventStreamType.All, EventStreamId.Default, position, CorrelationId.New()) with
        {
            Causation = [causation]
        },
        new ExpandoObject());
}
