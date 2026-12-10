// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Occurrences;

/// <summary>
/// Defines direct infrastructure storage for durable application work.
/// </summary>
public interface IOccurrencesStorage
{
    /// <summary>
    /// Inserts an occurrence without replacing an existing identity. Compares the fingerprint on replay.
    /// </summary>
    /// <param name="occurrence">The validated ingress facts.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<OccurrenceRecordResult> Record(Occurrence occurrence);

    /// <summary>
    /// Reads durable delivery facts.
    /// </summary>
    /// <param name="id">The occurrence identity.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<Occurrence?> Get(OccurrenceId id);

    /// <summary>
    /// Reads the occurrences for a trigger.
    /// </summary>
    /// <param name="trigger">The trigger identity.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<IEnumerable<Occurrence>> GetForTrigger(TriggerId trigger);

    /// <summary>
    /// Gets every non-terminal occurrence and at most <paramref name="limit"/> terminal occurrences for the trigger.
    /// </summary>
    /// <remarks>Terminal recency uses the schedule due instant, falling back to the recording instant for unscheduled work. There is no terminal transition timestamp. Ties are resolved consistently within each storage provider.</remarks>
    /// <param name="trigger">The trigger identity.</param>
    /// <param name="limit">The maximum number of terminal rows, or zero or less to omit terminal rows.</param>
    /// <returns>The occurrences in the snapshot window.</returns>
    async Task<IEnumerable<Occurrence>> GetWindowForTrigger(TriggerId trigger, int limit) =>
        OccurrenceSnapshotWindow.Select(await GetForTrigger(trigger), limit);

    /// <summary>
    /// Reads the claimable-now count and next wake instant from pending and leased rows only.
    /// </summary>
    /// <param name="trigger">The trigger identity.</param>
    /// <param name="now">The kernel instant.</param>
    /// <returns>The wake state.</returns>
    async Task<OccurrenceWakeState> GetWakeState(TriggerId trigger, DateTimeOffset now) =>
        OccurrenceWakeState.From(await GetForTrigger(trigger), now);

    /// <summary>
    /// Reads exhausted, expired leases in ascending expiry order, with ties in a stable provider order.
    /// </summary>
    /// <param name="trigger">The trigger identity.</param>
    /// <param name="now">The inclusive lease expiry cutoff.</param>
    /// <param name="maxAttempts">The positive attempt threshold for exhaustion.</param>
    /// <param name="limit">The maximum candidates, or a nonpositive value for an empty result.</param>
    /// <returns>The exhausted leases.</returns>
    async Task<IEnumerable<Occurrence>> GetExhaustedLeases(TriggerId trigger, DateTimeOffset now, int maxAttempts, int limit) => limit <= 0
        ? []
        : (await GetForTrigger(trigger))
            .Where(occurrence => occurrence.State == OccurrenceState.Leased && occurrence.LeaseExpiry <= now && occurrence.Attempts >= maxAttempts)
            .OrderBy(occurrence => occurrence.LeaseExpiry)
            .ThenBy(occurrence => occurrence.Id.Value, StringComparer.Ordinal)
            .Take(limit)
            .ToArray();

    /// <summary>
    /// Reads one page of occurrences in any state, in a stable provider-defined identity order.
    /// </summary>
    /// <param name="trigger">The trigger identity.</param>
    /// <param name="after">The last identity of the previous page, or null to start from the first.</param>
    /// <param name="pageSize">The maximum occurrences per page.</param>
    /// <returns>The occurrences on the page.</returns>
    async Task<IEnumerable<Occurrence>> GetPageForTrigger(TriggerId trigger, OccurrenceId? after, int pageSize) => pageSize <= 0
        ? []
        : (await GetForTrigger(trigger))
            .Where(occurrence => after is null || StringComparer.Ordinal.Compare(occurrence.Id.Value, after.Value) > 0)
            .OrderBy(occurrence => occurrence.Id.Value, StringComparer.Ordinal)
            .Take(pageSize)
            .ToArray();

    /// <summary>
    /// Atomically claims due work in due or recording order, incrementing epoch and attempts.
    /// </summary>
    /// <remarks>Storage implementations should read only the trigger's leases and claim window, not its entire backlog.</remarks>
    /// <param name="trigger">The trigger identity.</param>
    /// <param name="worker">The worker identity.</param>
    /// <param name="now">The kernel instant.</param>
    /// <param name="duration">The lease duration.</param>
    /// <param name="max">The maximum claims.</param>
    /// <param name="maxInFlight">The maximum live leases per trigger.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<IEnumerable<Occurrence>> Claim(TriggerId trigger, string worker, DateTimeOffset now, TimeSpan duration, int max, int maxInFlight);

    /// <summary>
    /// Renews the current epoch, including an expired but unsuperseded lease.
    /// </summary>
    /// <param name="token">The lease token.</param>
    /// <param name="expiry">The new kernel expiry.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<OccurrenceLeaseResult> Renew(LeaseToken token, DateTimeOffset expiry);

    /// <summary>
    /// Completes the current epoch; repeating the completing epoch is idempotent.
    /// </summary>
    /// <param name="token">The lease token.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<OccurrenceLeaseResult> Complete(LeaseToken token);

    /// <summary>
    /// Fails the current leased epoch without changing its attempt count.
    /// </summary>
    /// <param name="token">The lease token.</param>
    /// <param name="error">The error.</param>
    /// <param name="nextAttempt">The retry instant; null means quarantine.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<OccurrenceLeaseResult> Fail(LeaseToken token, string error, DateTimeOffset? nextAttempt);

    /// <summary>
    /// Re-arms a quarantined occurrence, preserving the fencing epoch.
    /// </summary>
    /// <param name="id">The occurrence identity.</param>
    /// <returns>The durable storage outcome.</returns>
    Task<bool> RetryQuarantined(OccurrenceId id);

    /// <summary>
    /// Atomically re-arms quarantined work and records the operator.
    /// </summary>
    /// <param name="id">The occurrence identity.</param>
    /// <param name="principal">The authenticated operator.</param>
    /// <param name="now">The kernel instant.</param>
    /// <returns>Whether the occurrence was re-armed.</returns>
    /// <exception cref="OccurrencesStorageNotSupported">The provider has not implemented audited recovery.</exception>
    Task<bool> RetryQuarantined(OccurrenceId id, string principal, DateTimeOffset now) => throw new OccurrencesStorageNotSupported();

    /// <summary>
    /// Expires only the disconnected worker's live leases, without changing epochs.
    /// </summary>
    /// <param name="worker">The connection identity used as lease owner.</param>
    /// <param name="now">The kernel instant.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="OccurrencesStorageNotSupported">The provider has not implemented disconnect expiry.</exception>
    Task ExpireLeases(string worker, DateTimeOffset now) => throw new OccurrencesStorageNotSupported();

    /// <summary>
    /// Tests for unfinished work without reading occurrence payloads or completed history.
    /// </summary>
    /// <param name="trigger">The trigger identity.</param>
    /// <returns>Whether pending or leased work exists.</returns>
    /// <exception cref="OccurrencesStorageNotSupported">The provider has not implemented queue discovery.</exception>
    Task<bool> HasPendingForTrigger(TriggerId trigger) => throw new OccurrencesStorageNotSupported();

    /// <summary>
    /// Discovers triggers with pending or leased work, independently of event-log data.
    /// </summary>
    /// <returns>The triggers to rehydrate.</returns>
    /// <exception cref="OccurrencesStorageNotSupported">The provider has not implemented queue discovery.</exception>
    Task<IEnumerable<TriggerId>> GetPendingTriggers() => throw new OccurrencesStorageNotSupported();
}
