// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache;

public class when_one_shot_ensure_joins_a_refresh_that_aged_out : given.a_cached_database
{
    Exception? _failure;

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromSeconds(3));
        _raw.Hold = true;
        var ensure = _lease.Ensure();
        _clock.Advance(TimeSpan.FromSeconds(3));
        _raw.Release();
        _failure = await Catch.Exception(async () => await ensure);
    }

    [Fact] void should_read_again_instead_of_failing() => _failure.ShouldBeNull();
    [Fact] void should_authorize_delivery() => Catch.Exception(_lease.Check).ShouldBeNull();
}
