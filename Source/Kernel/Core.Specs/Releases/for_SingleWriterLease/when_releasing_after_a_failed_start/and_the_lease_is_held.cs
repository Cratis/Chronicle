// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.SingleWriter.for_SingleWriterLease.when_releasing_after_a_failed_start;

public class and_the_lease_is_held : given.a_keeper
{
    async Task Because()
    {
        await Observer.OnStart(CancellationToken.None);
        await Keeper.ReleaseAfterFailedStart();
        Time.Advance(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_release_the_owner_lease() => Storage.Received(1).Release(Keeper.Owner, Arg.Any<CancellationToken>());
    [Fact] void should_not_hold_the_lease() => Keeper.IsHeld.ShouldBeFalse();
    [Fact] void should_cancel_the_watchdog() => FailFast.DidNotReceive().FailFast(Arg.Any<string>());
}
