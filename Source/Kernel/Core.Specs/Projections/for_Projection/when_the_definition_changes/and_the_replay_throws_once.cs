// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_replay_throws_once : given.a_projection_with_an_exhausted_subscription_budget
{
    readonly List<string> _started = [];

    void Establish() => _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(
        _ => Task.FromException<DefinitionChangeReplay>(new TimeoutException()),
        call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            _started.Add(request.ChangeId);
            return Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId));
        });

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_start_the_replay_once() => _started.Count.ShouldEqual(1);

    [Fact]
    async Task should_not_recommend_a_replay() =>
        await _recommendations.DidNotReceive().Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>());
}
