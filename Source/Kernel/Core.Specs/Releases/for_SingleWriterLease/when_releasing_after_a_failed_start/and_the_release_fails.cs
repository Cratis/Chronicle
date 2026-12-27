// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clustering;

namespace Cratis.Chronicle.SingleWriter.for_SingleWriterLease.when_releasing_after_a_failed_start;

public class and_the_release_fails : given.a_keeper
{
    Exception? _error;

    void Establish() => Storage.Release(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("The storage is gone")));

    async Task Because()
    {
        await Observer.OnStart(CancellationToken.None);
        _error = await Catch.Exception(Keeper.ReleaseAfterFailedStart);
    }

    [Fact] void should_not_fail() => _error.ShouldBeNull();
}
