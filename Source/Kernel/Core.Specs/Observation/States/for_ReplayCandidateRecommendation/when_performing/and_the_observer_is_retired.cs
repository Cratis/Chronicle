// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.States.for_ReplayCandidateRecommendation.when_performing;

public class and_the_observer_is_retired : given.a_replay_candidate_recommendation
{
    void Establish()
    {
        // A retired observer can still carry the pending replay it had when it was retired; that replay will not run.
        ObserverIs(ObserverState.Empty with
        {
            RunningState = ObserverRunningState.Quarantined,
            AlertDisposition = AlertDisposition.Retired,
            IsReplaying = true
        });
    }

    async Task Because() => _error = await Catch.Exception(_recommendation.Perform);

    [Fact] void should_not_be_performed() => _error.ShouldBeOfExactType<RecommendationNotPerformed>();
    [Fact] void should_keep_the_recommendation() => _storageStats.Clears.ShouldEqual(0);
    [Fact] void should_say_it_is_retired() => _error.Message.ShouldContain("is retired");
}
