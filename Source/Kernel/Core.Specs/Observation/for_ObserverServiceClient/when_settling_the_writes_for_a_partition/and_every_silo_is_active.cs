// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverServiceClient.when_settling_the_writes_for_a_partition;

public class and_every_silo_is_active : given.two_silos
{
    Task Because() => Settle(SiloStatus.Active);

    [Fact] void should_settle_on_the_first_silo() => _first.Received(1).SettleWritesFor(_details, _partition);
    [Fact] void should_settle_on_the_second_silo() => _second.Received(1).SettleWritesFor(_details, _partition);
}
