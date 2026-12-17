// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// Defines the storage of scheduled appends of one namespace. Every transition is a compare-and-set, so a cancel and a delivery
/// cannot both win and a replaced revision cannot be delivered.
/// </summary>
public interface IScheduledAppendsStorage
{
    /// <summary>
    /// Stores a schedule as the next revision of its key, or leaves a pending schedule with the same fingerprint as it is.
    /// </summary>
    /// <param name="schedule">The schedule. Its revision is assigned by the storage.</param>
    /// <returns>The outcome and the revision now stored.</returns>
    Task<ScheduleResult> Schedule(ScheduledAppend schedule);

    /// <summary>
    /// Cancels a pending schedule.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>The outcome.</returns>
    Task<CancelResult> Cancel(string eventSequenceId, string key, DateTimeOffset now);

    /// <summary>
    /// Gets a schedule.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <returns>The schedule, or null when there is none.</returns>
    Task<ScheduledAppend?> Get(string eventSequenceId, string key);

    /// <summary>
    /// Gets schedules, oldest due first.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="eventSourceId">Only the schedules of this event source, or all when null.</param>
    /// <param name="state">Only the schedules in this state, or all when null.</param>
    /// <param name="limit">The most schedules to return.</param>
    /// <returns>The schedules.</returns>
    Task<IEnumerable<ScheduledAppend>> GetMany(string eventSequenceId, string? eventSourceId, ScheduledAppendState? state, int limit);

    /// <summary>
    /// Gets the schedules to deliver: pending ones whose next attempt has come, and claimed ones whose lease has expired.
    /// </summary>
    /// <param name="now">The current instant.</param>
    /// <param name="limit">The most schedules to return.</param>
    /// <returns>The schedules, oldest first.</returns>
    Task<IEnumerable<ScheduledAppend>> GetDue(DateTimeOffset now, int limit);

    /// <summary>
    /// Gets the instant the next delivery is due, whether pending or a claim that expires.
    /// </summary>
    /// <returns>The instant, or null when nothing is outstanding.</returns>
    Task<DateTimeOffset?> GetNextDue();

    /// <summary>
    /// Claims a schedule for delivery.
    /// </summary>
    /// <param name="schedule">The schedule as it was read, which fixes the revision and state the claim is made against.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="leaseExpiry">When the claim ends if the delivery does not finish.</param>
    /// <returns>True when the claim was made, false when the schedule changed.</returns>
    Task<bool> TryClaim(ScheduledAppend schedule, DateTimeOffset now, DateTimeOffset leaseExpiry);

    /// <summary>
    /// Records that the event was appended.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <param name="revision">The revision that was delivered.</param>
    /// <param name="sequenceNumber">The sequence number the event got.</param>
    /// <param name="deliveredAt">When it was appended.</param>
    /// <returns>True when recorded, false when the revision is no longer the one claimed.</returns>
    Task<bool> MarkDelivered(string eventSequenceId, string key, long revision, ulong sequenceNumber, DateTimeOffset deliveredAt);

    /// <summary>
    /// Records a refused delivery: back to pending for another attempt, or failed.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <param name="revision">The revision that was refused.</param>
    /// <param name="error">The refusal.</param>
    /// <param name="nextAttempt">When to try again, or null to stop and mark it failed.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>True when recorded, false when the revision is no longer the one claimed.</returns>
    Task<bool> RecordRefusal(string eventSequenceId, string key, long revision, string error, DateTimeOffset? nextAttempt, DateTimeOffset now);

    /// <summary>
    /// Returns a claimed schedule to pending without recording a delivery attempt.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <param name="revision">The revision that was postponed.</param>
    /// <param name="reason">The reason for postponing.</param>
    /// <param name="nextAttempt">When to try again.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>True when postponed, false when the revision is no longer the one claimed.</returns>
    Task<bool> Postpone(string eventSequenceId, string key, long revision, string reason, DateTimeOffset nextAttempt, DateTimeOffset now);

    /// <summary>
    /// Removes the schedules that ended before an instant: delivered, cancelled and failed ones.
    /// </summary>
    /// <param name="endedBefore">The instant.</param>
    /// <returns>The number removed.</returns>
    Task<int> Purge(DateTimeOffset endedBefore);
}
