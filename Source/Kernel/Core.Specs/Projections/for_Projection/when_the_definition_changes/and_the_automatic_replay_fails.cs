// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_automatic_replay_fails : given.a_projection_with_an_exhausted_subscription_budget
{
    Exception? _error;

    void Establish()
    {
        _observer.GetEventTypes().Returns(EventTypeSet.From([new("current-event", EventTypeGeneration.First)]));
        _observer.Replay().Returns(Task.FromException<JobId>(new TimeoutException()));
    }

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        _error = await Catch.Exception(_silo.TimerRegistry.FireAllAsync);
    }

    [Fact] void should_complete_the_timer_turn() => _error.ShouldBeNull();

    [Fact]
    Task should_recommend_a_replay() => _recommendations.Received(1).Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
        Arg.Any<RecommendationDescription>(),
        Arg.Is<ReplayCandidateRequest>(request =>
            request.ObserverKey == new ObserverKey(_definition.Identifier, _eventStore, _namespace, _definition.EventSequenceId) &&
            request.ChangeId == DefinitionChangeIdentity.For(_definition)));

    [Fact] void should_leave_no_active_timers() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
