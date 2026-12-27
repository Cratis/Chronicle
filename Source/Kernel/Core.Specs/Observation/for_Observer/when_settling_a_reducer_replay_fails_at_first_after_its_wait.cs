// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_settling_a_reducer_replay_fails_at_first_after_its_wait : given.a_reducer_with_a_missing_replay_job
{
    bool _heldAfterTheFailure;
    bool _failedAfterTheFailure;
    bool _keptTheClaim;

    async Task Because()
    {
        await RouteAndRepair();
        var epoch = Claim.Epoch;
        var reducer = await _eventStoreStorage.Reducers.Get(_observerId.Value);
        _eventStoreStorage.Reducers.Get(Arg.Any<ReducerId>()).Returns(Task.FromException<ReducerDefinition>(new IOException("The definition could not be read")));
        await AdvanceAndCheck(_wait);
        _heldAfterTheFailure = IsHeld;
        _failedAfterTheFailure = Failed.Any();
        _keptTheClaim = Claim.Epoch == epoch;

        _eventStoreStorage.Reducers.Get(Arg.Any<ReducerId>()).Returns(Task.FromResult(reducer));
        await AdvanceAndCheck(TimeSpan.FromMinutes(1));
    }

    [Fact] void should_keep_the_partition_held_after_the_failure() => _heldAfterTheFailure.ShouldBeTrue();
    [Fact] void should_not_fail_the_partition_before_it_can_be_settled() => _failedAfterTheFailure.ShouldBeFalse();
    [Fact] void should_not_take_another_claim() => _keptTheClaim.ShouldBeTrue();
    [Fact] void should_release_the_partition_on_the_next_check() => IsHeld.ShouldBeFalse();
    [Fact] void should_fail_the_partition_for_a_rebuild_on_the_next_check() => Failed.Single().ReplayEpoch.ShouldNotBeNull();
}
