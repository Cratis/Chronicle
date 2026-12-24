// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverServiceClient.when_settling_the_writes_for_a_partition;

public class and_a_silo_is_gone : given.two_silos
{
    Task Because() => Settle(SiloStatus.Dead);

    [Fact] void should_settle_on_the_active_silo() => _first.Received(1).SettleWritesFor(_details, _partition);
    [Fact] void should_not_ask_the_silo_that_is_gone() => _second.DidNotReceive().SettleWritesFor(_details, _partition);
}
