// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_stale_catch_up_registers_its_scope : given.a_newer_catch_up_started_after_a_stale_one
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_refuse_the_registration(bool withCurrentEpoch)
    {
        await StartNewerCatchUp();
        var epoch = _newerClaim!.Epoch.Value;
        var job = withCurrentEpoch ? _staleJob : _newerJob;

        var accepted = await _observer.RegisterCatchingUpPartitions(job, withCurrentEpoch ? epoch : epoch + 1, [(Key)"stale-partition"]);

        accepted.ShouldBeFalse();
        _stateStorage.State.CatchingUpPartitions.ShouldNotContain((Key)"stale-partition");
    }
}
