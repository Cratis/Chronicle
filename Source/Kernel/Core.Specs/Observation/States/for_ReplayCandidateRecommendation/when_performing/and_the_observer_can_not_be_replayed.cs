// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Observation.States.for_ReplayCandidateRecommendation.when_performing;

public class and_the_observer_can_not_be_replayed : given.a_replay_candidate_recommendation
{
    async Task Because() => _error = await Catch.Exception(_recommendation.Perform);

    [Fact] void should_not_be_performed() => _error.ShouldBeOfExactType<RecommendationNotPerformed>();
    [Fact] void should_keep_the_recommendation() => _storageStats.Clears.ShouldEqual(0);
    [Fact] void should_name_the_observer() => _error.Message.ShouldContain("'some-observer'");
}
