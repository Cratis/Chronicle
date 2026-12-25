// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clustering;

namespace Cratis.Chronicle.SingleWriter.for_SingleWriterLease.when_releasing_after_a_failed_start;

/// <summary>
/// Grains may be writing by then, so only the silo's own stop may release the lease.
/// </summary>
public class and_the_silo_became_active : given.a_keeper
{
    bool _held;

    async Task Because()
    {
        await Observer.OnStart(CancellationToken.None);
        await BecomeActiveObserver.OnStart(CancellationToken.None);
        await Keeper.ReleaseAfterFailedStart();
        _held = Keeper.IsHeld;
    }

    [Fact] void should_keep_the_lease() => _held.ShouldBeTrue();
    [Fact] void should_not_release_it() => Storage.DidNotReceive().Release(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<CancellationToken>());
}
