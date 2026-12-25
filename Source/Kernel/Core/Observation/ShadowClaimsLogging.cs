// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Claims;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Provides diagnostic logging for shadow ownership claims.
/// </summary>
internal static partial class ShadowClaimsLogging
{
    /// <summary>
    /// Reports a shadow claim disagreement without affecting delivery.
    /// </summary>
    /// <param name="logger">The observer logger.</param>
    /// <param name="observerId">The observer identifier.</param>
    /// <param name="divergence">The disagreement kind.</param>
    /// <param name="partition">The partition, or null for observer-wide work.</param>
    [LoggerMessage(LogLevel.Information, "Observer {ObserverId} shadow claim divergence {Divergence} for partition {Partition}")]
    internal static partial void ShadowClaimDivergence(this ILogger<Observer> logger, ObserverId observerId, ShadowClaimDivergence divergence, string? partition);

    /// <summary>
    /// Reports restoration of state predating the shadow claim protocol.
    /// </summary>
    /// <param name="logger">The observer logger.</param>
    /// <param name="observerId">The observer identifier.</param>
    [LoggerMessage(LogLevel.Debug, "Observer {ObserverId} shadow claims seeded from legacy state")]
    internal static partial void ShadowClaimsSeededFromLegacyState(this ILogger<Observer> logger, ObserverId observerId);

    /// <summary>
    /// Logs that a stored catch-up claim naming no job was dropped.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="observerId">The observer.</param>
    /// <param name="position">Where the catch-up would have started.</param>
    /// <param name="cursor">The next event sequence number of the observer.</param>
    [LoggerMessage(LogLevel.Information, "Dropped the stored catch-up claim of observer {ObserverId} because it names no job. The catch-up would have started from {Position}, and the next event of the observer is {Cursor}. Unhandled events are caught up as usual")]
    internal static partial void DroppedCatchUpClaimWithoutJob(this ILogger<Observer> logger, ObserverId observerId, EventSequenceNumber position, EventSequenceNumber cursor);

    /// <summary>
    /// Logs a shadow diagnostic failure without changing delivery behavior.
    /// </summary>
    /// <param name="logger">The observer logger.</param>
    /// <param name="observerId">The observer identifier.</param>
    /// <param name="exception">The diagnostic failure.</param>
    [LoggerMessage(LogLevel.Warning, "Observer {ObserverId} shadow claims failed; delivery is unchanged")]
    internal static partial void ShadowClaimsFailed(this ILogger<Observer> logger, ObserverId observerId, Exception exception);

    /// <summary>
    /// Logs that persisted shadow claims could not be restored, so the shadow ledger starts empty.
    /// </summary>
    /// <param name="logger">The observer logger.</param>
    /// <param name="observerId">The observer identifier.</param>
    /// <param name="exception">The restore failure.</param>
    [LoggerMessage(LogLevel.Warning, "Observer {ObserverId} could not restore its shadow claims; the shadow ledger starts empty and delivery is unchanged")]
    internal static partial void ShadowClaimsRestoreFailed(this ILogger<Observer> logger, ObserverId observerId, Exception exception);

    /// <summary>
    /// Logs that a job reported back after its claim had passed to newer work, so the claim was kept.
    /// </summary>
    /// <param name="logger">The observer logger.</param>
    /// <param name="observerId">The observer identifier.</param>
    /// <param name="holder">The kind of work the stale job ran as.</param>
    /// <param name="partition">The partition, or null for observer-wide work.</param>
    /// <param name="ownershipEpoch">The epoch the stale job was started under, or null when only its job identifier told.</param>
    [LoggerMessage(LogLevel.Information, "Observer {ObserverId} ignored a stale {Holder} release for partition {Partition} from epoch {OwnershipEpoch}; the claim belongs to newer work")]
    internal static partial void IgnoredStaleClaimRelease(this ILogger<Observer> logger, ObserverId observerId, ClaimHolderKind holder, string? partition, ulong? ownershipEpoch);
}
