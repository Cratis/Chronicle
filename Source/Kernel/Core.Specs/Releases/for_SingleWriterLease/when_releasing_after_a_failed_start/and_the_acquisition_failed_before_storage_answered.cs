// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.SingleWriter;

namespace Cratis.Chronicle.SingleWriter.for_SingleWriterLease.when_releasing_after_a_failed_start;

/// <summary>
/// Storage may have granted the lease before the connection to it failed.
/// </summary>
public class and_the_acquisition_failed_before_storage_answered : given.a_keeper
{
    Exception _error;

    void Establish()
    {
        Options.Clustering.SingleWriterLease.AcquireTimeout = TimeSpan.Zero;
        CreateKeeper();
        Storage.TryAcquire(Arg.Any<SingleWriterLeaseClaim>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<SingleWriterLeaseAttempt>(new InvalidOperationException("The connection was lost")));
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => Observer.OnStart(CancellationToken.None));
        await Keeper.ReleaseAfterFailedStart();
    }

    [Fact] void should_not_have_acquired_the_lease() => _error.ShouldBeOfExactType<SingleWriterLeaseNotAcquired>();
    [Fact] void should_release_its_own_lease() => Storage.Received(1).Release(Keeper.Owner, Arg.Any<CancellationToken>());
}
