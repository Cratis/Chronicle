// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_replay_throws_once : given.a_webhook_grain_with_replay_on_definition_change
{
    IRecommendationsManager _recommendations;
    int _calls;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        var observer = Substitute.For<IObserver>();
        observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            return ++_calls == 1
                ? Task.FromException<DefinitionChangeReplay>(new TimeoutException())
                : Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId));
        });
        _silo.AddProbe(_ => observer);
        _recommendations = Substitute.For<IRecommendationsManager>();
        _silo.AddProbe(_ => _recommendations);
        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_ask_again() => _calls.ShouldEqual(2);

    [Fact]
    Task should_not_recommend_a_replay() => _recommendations.DidNotReceive().Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>());
}
