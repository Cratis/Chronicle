// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.States.for_ReplayCandidateRecommendation.when_performing;

public class and_the_client_connects_before_a_second_attempt : given.a_replay_candidate_recommendation
{
    int _clearsAfterFirstAttempt;
    Exception _secondError;

    void Establish()
    {
        ObserverIs(ObserverState.Empty with { RunningState = ObserverRunningState.Disconnected });
        _observer.IsSubscribed().Returns(false);
    }

    async Task Because()
    {
        _error = await Catch.Exception(_recommendation.Perform);
        _clearsAfterFirstAttempt = _storageStats.Clears;

        _observer.IsSubscribed().Returns(true);
        _observer.Replay().Returns(JobId.New());
        _secondError = await Catch.Exception(_recommendation.Perform);
    }

    [Fact] void should_not_perform_the_first_attempt() => _error.ShouldBeOfExactType<RecommendationNotPerformed>();
    [Fact] void should_keep_the_recommendation_after_the_first_attempt() => _clearsAfterFirstAttempt.ShouldEqual(0);
    [Fact] void should_perform_the_second_attempt() => _secondError.ShouldBeNull();
    [Fact] void should_remove_the_recommendation_after_the_second_attempt() => _storageStats.Clears.ShouldEqual(1);
}
