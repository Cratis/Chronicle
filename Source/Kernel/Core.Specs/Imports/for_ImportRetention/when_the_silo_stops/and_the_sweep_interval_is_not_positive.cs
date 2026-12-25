// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports.for_ImportRetention.when_the_silo_stops;

public class and_the_sweep_interval_is_not_positive : given.an_import_retention
{
    Exception _exception;

    protected override TimeSpan SweepInterval => TimeSpan.Zero;

    async Task Because()
    {
        await StartWithTheSilo();
        _exception = await Catch.Exception(StopWithTheSilo);
    }

    [Fact] void should_not_fail_the_shutdown() => _exception.ShouldBeNull();
}
