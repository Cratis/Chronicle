// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The state of a scheduled append.
/// </summary>
/// <param name="Key">The key of the schedule.</param>
/// <param name="Revision">The revision of the key. It increases each time the key is scheduled again.</param>
/// <param name="EventSourceId">The event source the event is appended to.</param>
/// <param name="EventType">The event type, as its identifier and generation.</param>
/// <param name="Due">When the event is due to be appended.</param>
/// <param name="State">The state.</param>
/// <param name="ScheduledAt">When this revision was scheduled.</param>
/// <param name="Attempts">The deliveries that were refused.</param>
/// <param name="NextAttempt">When delivery is tried next, while it is pending.</param>
/// <param name="EndedAt">When it was delivered, cancelled or failed.</param>
/// <param name="SequenceNumber">The sequence number the event got, once delivered.</param>
/// <param name="LastError">The most recent refusal.</param>
public record ScheduledAppend(
    string Key,
    long Revision,
    EventSourceId EventSourceId,
    string EventType,
    DateTimeOffset Due,
    ScheduledAppendState State,
    DateTimeOffset ScheduledAt,
    int Attempts,
    DateTimeOffset? NextAttempt,
    DateTimeOffset? EndedAt,
    EventSequenceNumber? SequenceNumber,
    string? LastError);
