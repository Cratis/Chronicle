// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_activated_with_a_catch_up_claim_without_a_job;

public class and_its_job_was_still_starting : given.a_stored_catch_up_claim
{
    ulong _epoch;
    bool _accepted;

    async Task Establish()
    {
        StoreClaimFor(null);
        _epoch = StoredClaim!.Epoch.Value;
        await Crash();
    }

    async Task Because() => _accepted = await _observer.RegisterCatchingUpPartitions(JobId.New(), _epoch, [_waitingPartition]);

    [Fact] void should_accept_the_partitions_of_the_job_it_was_granted_for() => _accepted.ShouldBeTrue();
    [Fact] void should_keep_the_claim() => StoredClaim!.Epoch.Value.ShouldEqual(_epoch);
    [Fact] void should_not_log_a_dropped_claim() => DroppedClaimMessages.ShouldBeEmpty();
}
