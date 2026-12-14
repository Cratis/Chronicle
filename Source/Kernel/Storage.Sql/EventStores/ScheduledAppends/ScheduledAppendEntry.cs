// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ScheduledAppends;

/// <summary>
/// The row of a scheduled append: the facts delivery filters and orders by as columns, and the rest as JSON.
/// </summary>
public class ScheduledAppendEntry
{
    /// <summary>
    /// Gets or sets the hash of the event sequence and key.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the hash of the event sequence.
    /// </summary>
    public string EventSequence { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the hash of the event source.
    /// </summary>
    public string EventSource { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the revision.
    /// </summary>
    public long Revision { get; set; }

    /// <summary>
    /// Gets or sets the state.
    /// </summary>
    public ScheduledAppendState State { get; set; }

    /// <summary>
    /// Gets or sets the due UTC ticks.
    /// </summary>
    public long Due { get; set; }

    /// <summary>
    /// Gets or sets the UTC ticks of the next delivery attempt.
    /// </summary>
    public long? NextAttempt { get; set; }

    /// <summary>
    /// Gets or sets the UTC ticks the claim of a delivery ends.
    /// </summary>
    public long? Expiry { get; set; }

    /// <summary>
    /// Gets or sets the UTC ticks the schedule ended.
    /// </summary>
    public long? EndedAt { get; set; }

    /// <summary>
    /// Gets or sets the schedule as JSON.
    /// </summary>
    public string Data { get; set; } = string.Empty;

    /// <summary>
    /// Builds a row from a schedule.
    /// </summary>
    /// <param name="schedule">The schedule.</param>
    /// <returns>The row.</returns>
    public static ScheduledAppendEntry From(ScheduledAppend schedule) => new()
    {
        Id = Identity(schedule.EventSequenceId, schedule.Key),
        EventSequence = StorageIdentity(schedule.EventSequenceId),
        EventSource = StorageIdentity(schedule.EventSourceId),
        Revision = schedule.Revision,
        State = schedule.State,
        Due = schedule.Due.UtcTicks,
        NextAttempt = schedule.NextAttempt?.UtcTicks,
        Expiry = schedule.LeaseExpiry?.UtcTicks,
        EndedAt = schedule.EndedAt?.UtcTicks,
        Data = JsonSerializer.Serialize(schedule)
    };

    /// <summary>
    /// Gets the row identity of a key in an event sequence.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <returns>The identity.</returns>
    public static string Identity(string eventSequenceId, string key) => StorageIdentity($"{eventSequenceId}\u001f{key}");

    /// <summary>
    /// Gets the fixed-width identity of a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The identity.</returns>
    public static string StorageIdentity(string value) => Occurrences.StorageIdentity.Hash(value);

    /// <summary>
    /// Reconstructs the schedule, taking what changes after it is stored from the columns.
    /// </summary>
    /// <returns>The schedule.</returns>
    public ScheduledAppend ToSchedule() => JsonSerializer.Deserialize<ScheduledAppend>(Data)! with
    {
        Revision = Revision,
        State = State,
        NextAttempt = NextAttempt.HasValue ? new DateTimeOffset(NextAttempt.Value, TimeSpan.Zero) : null,
        LeaseExpiry = Expiry.HasValue ? new DateTimeOffset(Expiry.Value, TimeSpan.Zero) : null,
        EndedAt = EndedAt.HasValue ? new DateTimeOffset(EndedAt.Value, TimeSpan.Zero) : null
    };
}
