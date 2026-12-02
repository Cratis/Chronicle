// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_exhausted_recommendation_add_fails : given.a_projection_with_an_exhausted_subscription_budget
{
    readonly TimeoutException _failure = new();
    Exception? _error;

    void Establish() => _recommendations
        .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>())
        .Returns(Task.FromException<RecommendationId>(_failure));

    async Task Because()
    {
        await ReachTheLastSubscriptionCheck();
        _error = await Catch.Exception(_silo.TimerRegistry.FireAllAsync);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_surface_the_original_failure() => Assert.Same(_failure, _error);

    [Fact] void should_log_one_scoped_error() => ShouldHaveScopedLog(LogLevel.Error, _failure);

    [Fact]
    async Task should_not_retry_the_add_or_rearm_the_timer()
    {
        await _recommendations.Received(1).Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>());
        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    }

    [Fact] async Task should_not_replay_automatically() => await _observer.DidNotReceive().Replay();
}
