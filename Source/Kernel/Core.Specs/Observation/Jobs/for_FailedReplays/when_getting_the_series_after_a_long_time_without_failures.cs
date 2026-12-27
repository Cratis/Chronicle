// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_FailedReplays;

public class when_getting_the_series_after_a_long_time_without_failures : given.failed_replays
{
    void Establish() => _jobs =
    [
        Replay(_now.AddHours(-1), _now, _observerKey),
        Replay(_now.AddHours(-5), _now.AddHours(-4), _observerKey)
    ];

    void Because() => _result = FailedReplays.SeriesIn(_jobs, _observerKey)!;

    [Fact] void should_only_count_the_last_one() => _result.Count.ShouldEqual(1);
    [Fact] void should_not_hold_the_next_replay_back() => _result.NextReplay.ShouldEqual(_now);
}
