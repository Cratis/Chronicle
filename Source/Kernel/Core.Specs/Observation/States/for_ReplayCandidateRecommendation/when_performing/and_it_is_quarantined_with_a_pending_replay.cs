// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.States.for_ReplayCandidateRecommendation.when_performing;

public class and_it_is_quarantined_with_a_pending_replay : given.a_replay_candidate_recommendation
{
    void Establish()
    {
        // The stored replay continues when the quarantine is cleared.
        ObserverIs(ObserverState.Empty with { RunningState = ObserverRunningState.Quarantined, IsReplaying = true });
    }

    async Task Because() => _error = await Catch.Exception(_recommendation.Perform);

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_remove_the_recommendation() => _storageStats.Clears.ShouldEqual(1);
}
