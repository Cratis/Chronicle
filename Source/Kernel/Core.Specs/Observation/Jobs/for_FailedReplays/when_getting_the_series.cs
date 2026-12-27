// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_FailedReplays;

public class when_getting_the_series : given.failed_replays
{
    /// <summary>
    /// The second one ran for four hours; it still follows the first one directly.
    /// </summary>
    void Establish() => _jobs =
    [
        Replay(_now.AddHours(-1), _now, _observerKey),
        Replay(_now.AddHours(-8), _now.AddHours(-7), _observerKey),
        Replay(_now.AddHours(-6), _now.AddHours(-2), _observerKey),
        Replay(_now.AddHours(-1), _now.AddMinutes(1), _otherObserverKey),
        Replay(_now.AddHours(-1), _now.AddMinutes(1), _observerKey, JobStatus.CompletedWithFailures)
    ];

    void Because() => _result = FailedReplays.SeriesIn(_jobs, _observerKey)!;

    [Fact] void should_count_the_failed_replays_of_the_observer() => _result.Count.ShouldEqual(3);
    [Fact] void should_end_with_the_last_one() => _result.LastJob.ShouldEqual(_jobs[0].Id);
    [Fact] void should_have_its_reason() => _result.Reason.ShouldEqual("Failed at 12");
    [Fact] void should_hold_the_next_replay_back_from_when_it_failed() => _result.NextReplay.ShouldEqual(_now + ReplayRestartBackoff.DelayAfter(3));
}
