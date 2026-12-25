// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RecountEventStatisticsOnSql.when_applying_up;

public class and_the_namespace_has_no_statistics_observer : given.a_recount_patch
{
    void Establish() => _states.GetAllWithoutProvisioning().Returns(Task.FromResult<IEnumerable<ObserverState>>([]));

    async Task Because() => await _patch.Up();

    [Fact] void should_still_register_the_corrected_definition() => _kernelProjections.Received(1).DiscoverAndRegister(_eventStore);
    [Fact] void should_not_replay_anything() => _observer.DidNotReceive().Replay();
}
