// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.States.for_ReplayCandidateRecommendation.when_performing;

public class and_the_call_times_out : given.a_replay_candidate_recommendation
{
    void Establish() => _observer.Replay().Returns(Task.FromException<JobId>(new TimeoutException()));

    async Task Because() => _error = await Catch.Exception(_recommendation.Perform);

    [Fact] void should_report_the_timeout() => _error.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_keep_the_recommendation() => _storageStats.Clears.ShouldEqual(0);
}
