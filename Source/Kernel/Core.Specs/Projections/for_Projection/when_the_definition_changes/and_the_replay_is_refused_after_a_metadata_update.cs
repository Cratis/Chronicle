// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_replay_is_refused_after_a_metadata_update : given.a_projection_with_a_queued_structural_replay
{
    IRecommendationsManager _recommendations;
    string _originalChangeId;

    async Task Establish()
    {
        _definition = _definition with { Version = "1.0.0", SubscribesToAllEvents = true };
        _originalChangeId = DefinitionChangeIdentity.For(_definition);
        _storage.GetEventStore(Arg.Any<EventStoreName>()).ReadModels.Get(_definition.ReadModel).Returns(
            for_ProjectionsManager.given.a_projections_manager_grain.CreateReadModelDefinition(_definition.ReadModel));
        _recommendations = Substitute.For<IRecommendationsManager>();
        _silo.AddProbe(_ => _recommendations);
        _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
            Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Refused, JobId.NotSet, call.Arg<DefinitionChangeReplayRequest>().ChangeId)));

        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        await _grain.SetDefinition(_definition with { Version = "1.1.0" });
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact]
    async Task should_recommend_a_replay_for_the_original_change() => await _recommendations.Received(1)
        .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
            Arg.Any<RecommendationDescription>(),
            Arg.Is<ReplayCandidateRequest>(_ => _.ChangeId == _originalChangeId));
}
