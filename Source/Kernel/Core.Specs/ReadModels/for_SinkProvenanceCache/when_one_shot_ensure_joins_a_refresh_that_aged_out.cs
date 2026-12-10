// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache;

public class when_one_shot_ensure_joins_a_refresh_that_aged_out : given.a_cached_database
{
    Exception? _failure;
    bool _held;

    async Task Because()
    {
        // The poller starts a refresh that stalls; its snapshot is older than the window by the time it completes.
        _raw.Hold = true;
        _clock.Advance(TimeSpan.FromSeconds(3));
        _held = _raw.HasHeldRead;
        _clock.Advance(TimeSpan.FromSeconds(3));
        var ensure = _lease.Ensure();
        _raw.Release();
        _failure = await Catch.Exception(async () => await ensure);
    }

    [Fact] void should_have_joined_a_held_refresh() => _held.ShouldBeTrue();
    [Fact] void should_read_again_instead_of_failing() => _failure.ShouldBeNull();
    [Fact] void should_have_read_a_second_time() => _raw.Reads.ShouldEqual(2);
    [Fact] void should_authorize_delivery() => Catch.Exception(_lease.Check).ShouldBeNull();
}
