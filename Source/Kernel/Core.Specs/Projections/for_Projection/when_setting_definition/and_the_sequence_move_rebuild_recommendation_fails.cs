// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_sequence_move_rebuild_recommendation_fails : given.a_projection_adding_historical_event_mappings
{
    readonly TimeoutException _recommendationFailure = new();
    ProjectionDefinition _laterDefinition;

    void Establish()
    {
        _options.Value.Returns(new ChronicleOptions { Observers = new Observers { DefinitionEvolution = DefinitionEvolutionPolicy.Manual } });
        _stored = _stored with { EventSequenceId = new EventSequenceId("inbox-the-store") };
        _stateStorage.State = _stored;
        _candidate = _candidate with { EventSequenceId = EventSequenceId.Log };
        _laterDefinition = _candidate with { ReadModel = "the-updated-read-model" };

        var moveChangeId = DefinitionChangeIdentity.For(_candidate);
        _observer.ReplayForDefinitionChange(Arg.Is<DefinitionChangeReplayRequest>(request => request.ChangeId == moveChangeId))
            .Returns(_ => Task.FromException<DefinitionChangeReplay>(new TimeoutException()));
        var recommendations = Substitute.For<IRecommendationsManager>();
        recommendations.Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
                Arg.Any<RecommendationDescription>(), Arg.Is<ReplayCandidateRequest>(request => request.ChangeId == moveChangeId))
            .Returns(Task.FromException<RecommendationId>(_recommendationFailure));
        _silo.AddProbe(_ => recommendations);
        _storage.GetEventStore(Arg.Any<EventStoreName>()).ReadModels.Get(_laterDefinition.ReadModel)
            .Returns(for_ProjectionsManager.given.a_projections_manager_grain.CreateReadModelDefinition(_laterDefinition.ReadModel));
    }

    async Task Because()
    {
        await _grain.SetDefinition(_candidate);
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }

        try
        {
            await _silo.TimerRegistry.FireAllAsync();
        }
        catch (TimeoutException exception) when (exception == _recommendationFailure)
        {
            await _grain.SetDefinition(_laterDefinition);
            await _silo.TimerRegistry.FireAllAsync();
        }
    }

    [Fact] void should_still_rebuild_on_the_later_edit() => _startedReplays.ShouldContainOnly(DefinitionChangeIdentity.For(_laterDefinition));
}
