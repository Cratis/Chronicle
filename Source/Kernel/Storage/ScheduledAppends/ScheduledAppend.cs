// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// The durable record of one scheduled append: the latest revision of a key in an event sequence.
/// </summary>
/// <param name="EventSequenceId">The event sequence the event is appended to.</param>
/// <param name="Key">The caller's key, unique in the event sequence.</param>
/// <param name="Revision">The revision of the key. It increases each time the key is scheduled with different content or after it ended.</param>
/// <param name="EventSourceId">The event source the event is appended to.</param>
/// <param name="EventType">The identifier of the event type.</param>
/// <param name="Due">The instant the event is due to be appended.</param>
/// <param name="Payload">The event and how to append it, as the kernel serialized it.</param>
/// <param name="Fingerprint">The fingerprint of the scheduled content, so scheduling the same content again is a no-op.</param>
/// <param name="State">The state.</param>
/// <param name="ScheduledAt">When this revision was scheduled.</param>
/// <param name="Attempts">The delivery attempts that were refused.</param>
/// <param name="NextAttempt">When the next delivery is tried. It starts as the due time.</param>
/// <param name="LeaseExpiry">When the claim of a delivery in progress ends.</param>
/// <param name="EndedAt">When the schedule ended: delivered, cancelled or failed.</param>
/// <param name="SequenceNumber">The sequence number the event got.</param>
/// <param name="LastError">The most recent refusal.</param>
public record ScheduledAppend(
    string EventSequenceId,
    string Key,
    long Revision,
    string EventSourceId,
    string EventType,
    DateTimeOffset Due,
    string Payload,
    string Fingerprint,
    ScheduledAppendState State,
    DateTimeOffset ScheduledAt,
    int Attempts = 0,
    DateTimeOffset? NextAttempt = null,
    DateTimeOffset? LeaseExpiry = null,
    DateTimeOffset? EndedAt = null,
    ulong? SequenceNumber = null,
    string? LastError = null)
{
    /// <summary>
    /// Gets whether the schedule still has a delivery to make.
    /// </summary>
    public bool IsOutstanding => State is ScheduledAppendState.Pending or ScheduledAppendState.Delivering;
}
