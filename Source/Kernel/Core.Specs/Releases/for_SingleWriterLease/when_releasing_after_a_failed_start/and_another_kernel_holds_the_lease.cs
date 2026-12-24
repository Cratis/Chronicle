// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clustering;
using Cratis.Chronicle.Storage.SingleWriter;

namespace Cratis.Chronicle.SingleWriter.for_SingleWriterLease.when_releasing_after_a_failed_start;

public class and_another_kernel_holds_the_lease : given.a_keeper
{
    Exception _error;

    void Establish()
    {
        Options.Clustering.SingleWriterLease.AcquireTimeout = TimeSpan.Zero;
        Storage.TryAcquire(Arg.Any<SingleWriterLeaseClaim>(), Arg.Any<CancellationToken>()).Returns(new SingleWriterLeaseAttempt(false, null));
        CreateKeeper();
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => Observer.OnStart(CancellationToken.None));
        await Keeper.ReleaseAfterFailedStart();
    }

    [Fact] void should_have_failed_to_start() => _error.ShouldBeOfExactType<SingleWriterLeaseNotAcquired>();
    [Fact] void should_not_release_any_lease() => Storage.DidNotReceive().Release(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<CancellationToken>());
}
