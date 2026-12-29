// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Claims.for_ShadowClaimLedger.when_restoring;

/// <summary>
/// The highest epochs handed out are only recorded on the claims that are left out.
/// </summary>
public class what_can_be_read_without_a_revision : given.a_ledger
{
    void Because() => _ledger = ShadowClaimLedger.RestoreReadable(
        [
            new(_partition, ClaimHolderKind.PartitionReplay, null, 5, _resume, []),
            new(null!, ClaimHolderKind.PartitionReplay, null, 8, _resume, []),
            new("other", ClaimHolderKind.PartitionReplay, null, null!, _resume, [])
        ],
        new(ClaimHolderKind.ObserverCatchUp, null, 11, _resume, []),
        null);

    [Fact] void should_keep_the_readable_claim() => Claim().Epoch.Value.ShouldEqual(5UL);
    [Fact] void should_leave_out_the_observer_wide_claim() => _ledger.Snapshot().Wide.ShouldBeNull();
    [Fact] void should_continue_after_every_recorded_epoch() => _ledger.Snapshot().Revision.Value.ShouldEqual(11UL);
}
