// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_automatic_replay_does_not_start : given.a_webhook_with_two_namespaces_where_the_first_replay_fails
{
    void Establish() => _failingObserver.Replay().Returns(JobId.NotSet);

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact]
    Task should_recommend_a_replay_once() => _recommendations.Received(1).Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
        Arg.Any<RecommendationDescription>(),
        Arg.Is<ReplayCandidateRequest>(request => request.ChangeId == DefinitionChangeIdentity.For(_definition)));

    [Fact] void should_recommend_for_the_namespace_that_did_not_start_only() => _recommendationIdentities.Single().ShouldContain("failing-namespace");
}
