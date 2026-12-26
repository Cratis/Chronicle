// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_reading_the_read_models_takes_the_whole_pass : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    static readonly Key[] _morePartitions = ["waiting-partition-1", "waiting-partition-2"];
    readonly ManualTimeProvider _clock = new();
    int _replayedInTheFirstPass;

    public and_reading_the_read_models_takes_the_whole_pass() => _timeProvider = _clock;

    async Task Establish()
    {
        await HoldForTheSameCatchUp(_morePartitions);
        _sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(_ =>
        {
            _clock.Advance(TimeSpan.FromSeconds(12));
            return Task.FromResult(LastHandledPosition.At(_waitingEvent));
        });
    }

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        _replayedInTheFirstPass = _jobs.Count;
        await SettleAgain();
    }

    [Fact] void should_not_read_all_of_them_in_the_first_pass() => _replayedInTheFirstPass.ShouldEqual(2);
    [Fact] void should_replay_every_partition_in_the_end() => Stored.ReplayingPartitions.Count.ShouldEqual(3);
    [Fact] void should_not_keep_any_catch_up_hold() => Stored.CatchingUpPartitions.ShouldBeEmpty();
}
