// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_replay_keeps_throwing : given.a_webhook_grain_with_replay_on_definition_change
{
    IRecommendationsManager _recommendations;
    ReplayCandidateRequest? _request;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        var observer = Substitute.For<IObserver>();
        observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>())
            .Returns(_ => Task.FromException<DefinitionChangeReplay>(new TimeoutException()));
        _silo.AddProbe(_ => observer);
        _recommendations = Substitute.For<IRecommendationsManager>();
        _recommendations
            .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Do<ReplayCandidateRequest>(_ => _request = _))
            .Returns(RecommendationId.New());
        _silo.AddProbe(_ => _recommendations);
        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        for (var attempt = 0; attempt <= 20; attempt++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }
    }

    [Fact] void should_recommend_with_the_definition_change_id() => _request!.ChangeId.ShouldEqual(DefinitionChangeIdentity.For(_definition));

    [Fact]
    Task should_recommend_exactly_once() => _recommendations.Received(1).Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Any<ReplayCandidateRequest>());

    [Fact] void should_stop_retrying() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
