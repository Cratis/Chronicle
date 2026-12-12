// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_replaying.given;

/// <summary>
/// The live rehearsal Staging over production's orders has taken <c language="text">a</c> over, and removed
/// <c language="text">c</c>, before its orders are replayed. Its event log reads production's events 0 to 2 at the same
/// numbers, then its own event at 3 and the copies of production's later events.
/// </summary>
public class a_replay_of_a_live_rehearsal : for_OverlaySink.given.a_live_rehearsal_over_production
{
    protected static readonly ReplayContext _context = new(new ReadModelType("orders", ReadModelGeneration.First), "orders", "orders-revert", DateTimeOffset.UnixEpoch);

    async Task Establish()
    {
        await Apply("a", RehearsalEvent(3UL, SeededAt), Set(null, "status", "taken-over"));
        await _tombstones.MarkRemoved(KeyFor("c"));
    }

    /// <summary>
    /// Apply an event while replaying, through an overlay of the read model, as a replay writes: creating instances it does not have yet.
    /// </summary>
    /// <param name="overlay">The <see cref="OverlaySink"/> to write through.</param>
    /// <param name="row">The instance.</param>
    /// <param name="event">The event.</param>
    /// <param name="changes">The changes it makes.</param>
    /// <returns>Awaitable task.</returns>
    protected static async Task Rebuild(OverlaySink overlay, string row, AppendedEvent @event, params Change[] changes)
    {
        var initial = (await overlay.FindOrDefault(KeyFor(row)))?.Clone();
        await overlay.ApplyChanges(KeyFor(row), ChangesetFor(@event, initial, changes), @event.Context.SequenceNumber, SinkWriteMode.Always);
    }
}
