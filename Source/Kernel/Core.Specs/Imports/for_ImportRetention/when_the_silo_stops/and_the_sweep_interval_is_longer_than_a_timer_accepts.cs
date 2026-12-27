// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports.for_ImportRetention.when_the_silo_stops;

public class and_the_sweep_interval_is_longer_than_a_timer_accepts : given.an_import_retention
{
    Exception _error;

    protected override TimeSpan SweepInterval => TimeSpan.FromDays(60);

    async Task Because()
    {
        await StartWithTheSilo();
        _error = await Catch.Exception(StopWithTheSilo);
    }

    [Fact] void should_not_fail_the_shutdown() => _error.ShouldBeNull();
}
