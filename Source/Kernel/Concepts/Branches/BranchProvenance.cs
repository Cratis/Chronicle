// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Records how an event relates to rehearsals and branches, as causation stored with the event.
/// </summary>
/// <remarks>
/// <para>
/// An event appended in a rehearsal or branch records the watermark: the tail of the origin's event sequence it could
/// see when it was appended. Merging compares it with the origin to find conflicts, and a live rehearsal orders its own
/// events among its origin's by it.
/// </para>
/// <para>
/// An event merged into the origin records where it came from: the scope, the event sequence and the sequence number.
/// A live rehearsal skips events that came from itself.
/// </para>
/// <para>
/// An event of the origin's event log that a live rehearsal copied into its own event log records the sequence number it
/// has in the origin. Observers of the rehearsal apply it only to instances the rehearsal has copied, and only once.
/// </para>
/// <para>
/// An event appended in a branch records the branch - its name and identifier - so the event tells where it was
/// appended wherever it is read: through the branch, by its observers or by a client. Copies of the origin's events and
/// events merged out of the branch do not record it.
/// </para>
/// <para>
/// They are kept as causation so every storage keeps them without a schema change, and they are kept even when the
/// event store omits causation properties.
/// </para>
/// </remarks>
public static class BranchProvenance
{
    /// <summary>
    /// The property holding the origin tail sequence number of a watermark.
    /// </summary>
    public const string OriginTailProperty = "originTail";

    /// <summary>
    /// The property holding the namespace a merged event was appended in.
    /// </summary>
    public const string ScopeProperty = "scope";

    /// <summary>
    /// The property holding the event sequence a merged event was appended to.
    /// </summary>
    public const string EventSequenceProperty = "eventSequence";

    /// <summary>
    /// The property holding the sequence number a merged event had.
    /// </summary>
    public const string SequenceNumberProperty = "sequenceNumber";

    /// <summary>
    /// The property holding the sequence number a mirrored event has in the origin.
    /// </summary>
    public const string OriginSequenceNumberProperty = "originSequenceNumber";

    /// <summary>
    /// The property holding the name of the branch an event was appended in.
    /// </summary>
    public const string BranchNameProperty = "branchName";

    /// <summary>
    /// The property holding the identifier of the branch an event was appended in.
    /// </summary>
    public const string BranchIdProperty = "branchId";

    /// <summary>
    /// The <see cref="CausationType"/> recording the watermark of an event appended in a rehearsal or branch.
    /// </summary>
    public static readonly CausationType Watermark = new("BranchWatermark");

    /// <summary>
    /// The <see cref="CausationType"/> recording where a merged event came from.
    /// </summary>
    public static readonly CausationType Merge = new("BranchMerge");

    /// <summary>
    /// The <see cref="CausationType"/> recording that an event in a rehearsal's event log is a copy of an event of the origin's.
    /// </summary>
    public static readonly CausationType Mirror = new("BranchMirror");

    /// <summary>
    /// The <see cref="CausationType"/> recording the branch an event was appended in.
    /// </summary>
    public static readonly CausationType Append = new("BranchAppend");

    /// <summary>
    /// Check whether causation of a type must keep its properties.
    /// </summary>
    /// <param name="type">The <see cref="CausationType"/>.</param>
    /// <returns>True for watermarks, merges, mirrors and the branch an event was appended in.</returns>
    public static bool IsRetained(CausationType type) => type == Watermark || type == Merge || type == Mirror || type == Append;

    /// <summary>
    /// Create the causation recording the branch an event was appended in.
    /// </summary>
    /// <param name="branch">The <see cref="BranchReference"/> of the branch.</param>
    /// <param name="occurred">When the event was appended.</param>
    /// <returns>The <see cref="Causation"/>.</returns>
    public static Causation ForAppend(BranchReference branch, DateTimeOffset occurred) =>
        new(occurred, Append, new Dictionary<string, string>
        {
            [BranchNameProperty] = branch.Name.Value,
            [BranchIdProperty] = branch.Id.Value
        });

    /// <summary>
    /// Get the branch an event was appended in.
    /// </summary>
    /// <param name="causation">The causation of the event.</param>
    /// <returns>The <see cref="BranchReference"/>, or null for an event not appended in a branch and for a copy of an event of the origin.</returns>
    public static BranchReference? AppendedIn(IEnumerable<Causation>? causation)
    {
        if (causation is null)
        {
            return null;
        }

        Causation? entry = null;
        foreach (var item in causation)
        {
            if (item.Type == Mirror)
            {
                return null;
            }

            if (item.Type == Append)
            {
                entry = item;
            }
        }

        if (entry?.Properties is not { } properties ||
            !properties.TryGetValue(BranchNameProperty, out var name) || string.IsNullOrEmpty(name) ||
            !properties.TryGetValue(BranchIdProperty, out var id) || string.IsNullOrEmpty(id))
        {
            return null;
        }

        return new(name, id);
    }

    /// <summary>
    /// Create the causation recording that an event is a copy of an event of the origin's event log.
    /// </summary>
    /// <param name="originSequenceNumber">The sequence number the event has in the origin.</param>
    /// <param name="occurred">When the copy was made.</param>
    /// <returns>The <see cref="Causation"/>.</returns>
    public static Causation ForMirror(EventSequenceNumber originSequenceNumber, DateTimeOffset occurred) =>
        new(occurred, Mirror, new Dictionary<string, string> { [OriginSequenceNumberProperty] = Format(originSequenceNumber) });

    /// <summary>
    /// Get the sequence number an event has in the origin, when it is a copy of an event of the origin's event log.
    /// </summary>
    /// <param name="causation">The causation of the event.</param>
    /// <returns>The origin's sequence number, or null for an event of the rehearsal itself.</returns>
    public static EventSequenceNumber? MirroredFrom(IEnumerable<Causation> causation)
    {
        var entry = causation.LastOrDefault(_ => _.Type == Mirror);
        if (entry is null || !entry.Properties.TryGetValue(OriginSequenceNumberProperty, out var value))
        {
            return null;
        }

        return ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var sequenceNumber) ? new EventSequenceNumber(sequenceNumber) : null;
    }

    /// <summary>
    /// Check whether an event is a copy of an event of the origin's event log.
    /// </summary>
    /// <param name="causation">The causation of the event.</param>
    /// <returns>True for a mirrored event.</returns>
    public static bool IsMirrored(IEnumerable<Causation> causation) => causation.Any(_ => _.Type == Mirror);

    /// <summary>
    /// Create the causation recording a watermark.
    /// </summary>
    /// <param name="originTail">The tail of the origin's event sequence, or <see cref="EventSequenceNumber.BeforeFirst"/> when it had none.</param>
    /// <param name="occurred">When the event was appended.</param>
    /// <returns>The <see cref="Causation"/>.</returns>
    public static Causation ForWatermark(EventSequenceNumber originTail, DateTimeOffset occurred) =>
        new(occurred, Watermark, new Dictionary<string, string> { [OriginTailProperty] = Format(originTail.IsActualValue ? originTail : EventSequenceNumber.BeforeFirst) });

    /// <summary>
    /// Create the causation recording where a merged event came from.
    /// </summary>
    /// <param name="scope">The <see cref="BranchScope"/> the event was appended in.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> it was appended to.</param>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> it had.</param>
    /// <param name="occurred">When it was merged.</param>
    /// <returns>The <see cref="Causation"/>.</returns>
    public static Causation ForMerge(BranchScope scope, EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber, DateTimeOffset occurred) =>
        new(occurred, Merge, new Dictionary<string, string>
        {
            [ScopeProperty] = scope.ScopedNamespace.Value,
            [EventSequenceProperty] = eventSequenceId.Value,
            [SequenceNumberProperty] = Format(sequenceNumber)
        });

    /// <summary>
    /// Get the watermark an event recorded.
    /// </summary>
    /// <param name="causation">The causation of the event.</param>
    /// <returns>The origin tail, <see cref="EventSequenceNumber.BeforeFirst"/> when the origin had none, or null when none was recorded.</returns>
    public static EventSequenceNumber? WatermarkOf(IEnumerable<Causation> causation)
    {
        var entry = causation.LastOrDefault(_ => _.Type == Watermark);
        if (entry is null || !entry.Properties.TryGetValue(OriginTailProperty, out var value))
        {
            return null;
        }

        return ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var tail) ? new EventSequenceNumber(tail) : null;
    }

    /// <summary>
    /// Get the namespace of the rehearsal or branch a merged event came from.
    /// </summary>
    /// <param name="causation">The causation of the event.</param>
    /// <returns>The namespace the event was appended in, or null when it was not merged.</returns>
    public static EventStoreNamespaceName? MergedFrom(IEnumerable<Causation> causation)
    {
        var entry = causation.LastOrDefault(_ => _.Type == Merge);
        return entry is not null && entry.Properties.TryGetValue(ScopeProperty, out var value) ? new EventStoreNamespaceName(value) : null;
    }

    static string Format(EventSequenceNumber sequenceNumber) => sequenceNumber.Value.ToString(CultureInfo.InvariantCulture);
}
