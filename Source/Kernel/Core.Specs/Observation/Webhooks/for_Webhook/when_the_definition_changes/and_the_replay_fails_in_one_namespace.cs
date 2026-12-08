// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_replay_fails_in_one_namespace : given.a_webhook_with_two_namespaces_where_the_first_replay_fails
{
    Exception? _error;

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        _error = await Catch.Exception(_silo.TimerRegistry.FireAllAsync);
    }

    [Fact] void should_complete_the_timer_turn() => _error.ShouldBeNull();
    [Fact] Task should_still_replay_the_other_namespace() => _succeedingObserver.Received(1).Replay();

    [Fact]
    Task should_recommend_a_replay_once() => _recommendations.Received(1).Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
        Arg.Any<RecommendationDescription>(),
        Arg.Is<ReplayCandidateRequest>(request => request.ChangeId == DefinitionChangeIdentity.For(_definition)));

    [Fact] void should_recommend_for_the_failing_namespace_only() => _recommendationIdentities.Single().ShouldContain("failing-namespace");
}
