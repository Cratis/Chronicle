// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The rules for copying production's event log into the event log of a live rehearsal.
/// </summary>
/// <remarks>
/// <para>
/// A rehearsal sees production live. Its observers read one sequence, so production's events are copied into the
/// rehearsal's own event log by the grain that numbers the rehearsal's events. Before the rehearsal appends an event of
/// its own, every event production has at that moment is copied first, and the tail it copied up to is the event's
/// watermark. Positions in the rehearsal's event log are therefore assigned by one grain, never move, and order
/// production's events and the rehearsal's own by watermark.
/// </para>
/// <para>
/// Copying starts with the rehearsal's first event of its own: until then the rehearsal has no copy of any instance that
/// production's events could change. How far production's events have been copied is read back from the last event of
/// the rehearsal's event log: a copy names the sequence number it has in production, an event of the rehearsal its
/// watermark.
/// </para>
/// <para>
/// Events that were merged into production from the same rehearsal are not copied back: the rehearsal already has them.
/// </para>
/// </remarks>
public static class RehearsalMirroring
{
    /// <summary>
    /// Gets how far production's event log has been copied, from the last event of the rehearsal's event log.
    /// </summary>
    /// <param name="last">The last event of the rehearsal's event log, or null when it has none.</param>
    /// <returns>The last sequence number of production copied, <see cref="EventSequenceNumber.BeforeFirst"/> when production had none, or null when copying has not started.</returns>
    public static EventSequenceNumber? MirroredThrough(AppendedEvent? last) =>
        last is null
            ? null
            : BranchProvenance.MirroredFrom(last.Context.Causation) ?? BranchProvenance.WatermarkOf(last.Context.Causation);

    /// <summary>
    /// Gets the first sequence number of production to copy.
    /// </summary>
    /// <param name="mirroredThrough">How far production has been copied.</param>
    /// <returns>The first sequence number not copied yet.</returns>
    public static EventSequenceNumber FirstToMirror(EventSequenceNumber mirroredThrough) =>
        mirroredThrough.IsActualValue ? mirroredThrough.Next() : EventSequenceNumber.First;

    /// <summary>
    /// Check whether an event of production is copied into a rehearsal.
    /// </summary>
    /// <param name="event">The event of production.</param>
    /// <param name="rehearsal">The <see cref="BranchScope"/> of the rehearsal.</param>
    /// <returns>True unless the event was merged into production from the rehearsal itself.</returns>
    public static bool ShouldMirror(AppendedEvent @event, BranchScope rehearsal) =>
        BranchProvenance.MergedFrom(@event.Context.Causation) != rehearsal.ScopedNamespace;

    /// <summary>
    /// Create the copy of an event of production to append to the rehearsal's event log.
    /// </summary>
    /// <param name="event">The event of production.</param>
    /// <param name="sequenceNumber">The sequence number the copy gets in the rehearsal.</param>
    /// <param name="causedByChain">The identities that caused the event, as known to the rehearsal.</param>
    /// <param name="generationalContent">The content of every stored generation of the event, as stored by production.</param>
    /// <param name="copied">When the copy is made.</param>
    /// <returns>The <see cref="EventToAppendToStorage"/>.</returns>
    /// <remarks>
    /// The content is copied as production stored it. Rehearsals protect personal data with the keys of their namespace,
    /// so it is released the same way. The copy records the sequence number it has in production, which is what
    /// observers of the rehearsal decide by.
    /// </remarks>
    public static EventToAppendToStorage ToAppend(
        AppendedEvent @event,
        EventSequenceNumber sequenceNumber,
        IEnumerable<IdentityId> causedByChain,
        IDictionary<EventTypeGeneration, ExpandoObject> generationalContent,
        DateTimeOffset copied)
    {
        var context = @event.Context;
        var hashes = @event.GenerationalHashes.ToDictionary(_ => new EventTypeGeneration((uint)_.Key), _ => _.Value);
        hashes[context.EventType.Generation] = context.Hash;
        return new EventToAppendToStorage(
            sequenceNumber,
            context.EventSourceType,
            context.EventSourceId,
            context.EventStreamType,
            context.EventStreamId,
            context.EventType,
            context.CorrelationId,
            [.. context.Causation.Where(_ => _.Type != BranchProvenance.Mirror), BranchProvenance.ForMirror(context.SequenceNumber, copied)],
            causedByChain,
            context.Tags,
            context.Occurred,
            @event.Content,
            context.Hash,
            context.SubjectIsEventSourceId ? null : context.Subject)
        {
            EventSource = context.EventSource,
            NamedTags = [.. context.NamedTags],
            GenerationalContent = generationalContent,
            ContentHashes = hashes
        };
    }
}
