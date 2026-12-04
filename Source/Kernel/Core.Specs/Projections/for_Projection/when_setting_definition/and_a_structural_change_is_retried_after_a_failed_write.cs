// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_a_structural_change_is_retried_after_a_failed_write : given.a_historical_projection_whose_write_fails_once
{
    ProjectionDefinition _result;
    int _replayTimers;

    async Task Because()
    {
        _failure = await Catch.Exception(() => _grain.SetDefinition(_candidate));
        await _grain.SetDefinition(_candidate);
        _result = await _grain.GetDefinition();
        _replayTimers = _silo.TimerRegistry.NumberOfActiveTimers;
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_have_failed_the_first_attempt() => _failure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_apply_the_new_definition_on_the_retry() => _result.ShouldBeSame(_candidate);
    [Fact] async Task should_notify_subscribers_exactly_once() => await _subscriber.Received(1).OnProjectionDefinitionsChanged(_candidate);
    [Fact] void should_evolve_with_one_full_replay() => _replayTimers.ShouldEqual(1);
    [Fact] async Task should_replay_the_projection_once() => await _observer.Received(1).Replay();
}
