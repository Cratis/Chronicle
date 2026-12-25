// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_activated_with_a_catch_up_claim_without_a_job.given;

/// <summary>
/// An observer whose stored observer-wide catch-up claim started at the waiting event.
/// </summary>
public class a_stored_catch_up_claim : when_the_observer_catch_up_is_lost.given.a_partition_waiting_for_the_observer_catch_up
{
    readonly CapturingLogger<Observer> _capturedLogs = new();

    protected ObserverWideClaim? StoredClaim => _stateStorage.State.ObserverWideClaim;

    protected IEnumerable<string> DroppedClaimMessages => _capturedLogs.Entries
        .Select(_ => _.Message)
        .Where(_ => _.StartsWith("Dropped the stored catch-up claim", StringComparison.Ordinal));

    protected override ILogger<Observer> CreateLogger() => _capturedLogs;

    protected void StoreClaimFor(JobId? job) =>
        _stateStorage.State = _stateStorage.State with { ObserverWideClaim = _stateStorage.State.ObserverWideClaim! with { Job = job } };

    protected void HoldNoPartition() =>
        _stateStorage.State = _stateStorage.State with { CatchingUpPartitions = new HashSet<Key>() };

    protected void HandleEverything() =>
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = _laterEvent, NextEventSequenceNumber = _laterEvent.Next() };
}
