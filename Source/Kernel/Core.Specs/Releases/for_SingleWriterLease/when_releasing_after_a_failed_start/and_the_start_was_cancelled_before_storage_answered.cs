// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.SingleWriter;

namespace Cratis.Chronicle.SingleWriter.for_SingleWriterLease.when_releasing_after_a_failed_start;

/// <summary>
/// Storage may have granted the lease without the kernel ever hearing of it.
/// </summary>
public class and_the_start_was_cancelled_before_storage_answered : given.a_keeper
{
    void Establish() => Storage.TryAcquire(Arg.Any<SingleWriterLeaseClaim>(), Arg.Any<CancellationToken>()).Returns(new TaskCompletionSource<SingleWriterLeaseAttempt>().Task);

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var start = Observer.OnStart(cancellation.Token);
        await cancellation.CancelAsync();
        await Catch.Exception(() => start);
        await Keeper.ReleaseAfterFailedStart();
    }

    [Fact] void should_release_its_own_lease() => Storage.Received(1).Release(Keeper.Owner, Arg.Any<CancellationToken>());
}
