// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_replay_keeps_throwing : given.a_projection_with_an_exhausted_subscription_budget
{
    ReplayCandidateRequest? _request;

    void Establish()
    {
        _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>())
            .Returns(_ => Task.FromException<DefinitionChangeReplay>(new TimeoutException()));
        _recommendations
            .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Do<ReplayCandidateRequest>(_ => _request = _))
            .Returns(RecommendationId.New());
    }

    async Task Because()
    {
        await ReachTheLastSubscriptionCheck();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_recommend_a_replay_for_the_definition_change() => _request!.ChangeId.ShouldEqual(DefinitionChangeIdentity.For(_definition));

    [Fact] void should_recommend_for_the_projection() => _request!.ObserverId.Value.ShouldEqual(_definition.Identifier.Value);

    [Fact]
    async Task should_recommend_exactly_once() =>
        await _recommendations.Received(1).Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>());

    [Fact]
    async Task should_not_look_up_the_read_model_for_the_recommendation() =>
        await _readModelDefinitions.DidNotReceive().Get(Arg.Any<Cratis.Chronicle.Concepts.ReadModels.ReadModelIdentifier>());

    [Fact] void should_not_rearm_the_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
