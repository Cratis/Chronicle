// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverServiceClient.when_settling_the_writes_for_a_partition;

public class and_a_silo_is_leaving : given.two_silos
{
    Exception _shuttingDown;
    Exception _stopping;

    async Task Because()
    {
        _shuttingDown = await Catch.Exception(() => Settle(SiloStatus.ShuttingDown));
        _stopping = await Catch.Exception(() => Settle(SiloStatus.Stopping));
    }

    [Fact] void should_not_settle_while_it_is_shutting_down() => _shuttingDown.ShouldBeOfExactType<ObserverFlushFailed>();
    [Fact] void should_not_settle_while_it_is_stopping() => _stopping.ShouldBeOfExactType<ObserverFlushFailed>();
}
