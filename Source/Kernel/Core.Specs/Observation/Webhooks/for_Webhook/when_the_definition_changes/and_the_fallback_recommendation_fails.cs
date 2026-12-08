// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_fallback_recommendation_fails : given.a_webhook_with_two_namespaces_where_the_first_replay_fails
{
    Exception? _error;

    void Establish() => _recommendations
        .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>())
        .Returns(Task.FromException<RecommendationId>(new TimeoutException()));

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        _error = await Catch.Exception(_silo.TimerRegistry.FireAllAsync);
    }

    [Fact] void should_complete_the_timer_turn() => _error.ShouldBeNull();
    [Fact] Task should_still_replay_the_other_namespace() => _succeedingObserver.Received(1).Replay();
}
