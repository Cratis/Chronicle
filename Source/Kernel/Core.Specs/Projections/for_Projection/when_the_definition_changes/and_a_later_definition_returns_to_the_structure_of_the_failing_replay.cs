// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_a_later_definition_returns_to_the_structure_of_the_failing_replay : given.a_projection_grain_with_replay_on_definition_change
{
    ProjectionDefinition _latestDefinition;

    async Task Establish()
    {
        _definition = _definition with { Version = "1.0.0", SubscribesToAllEvents = true };
        _latestDefinition = _definition with { Version = "3.0.0" };
        _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(
            _ => Task.FromException<DefinitionChangeReplay>(new TimeoutException()),
            call =>
            {
                var request = call.Arg<DefinitionChangeReplayRequest>();
                _startedReplays.Add(request.ChangeId);
                return Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId));
            });

        await _grain.SetDefinition(_definition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    async Task Because()
    {
        await _grain.SetDefinition(_definition with { Version = "2.0.0", AutoMap = AutoMap.Disabled });
        await _grain.SetDefinition(_latestDefinition);
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_start_only_the_latest_replay() => _startedReplays.Single().ShouldEqual(DefinitionChangeIdentity.For(_latestDefinition));
}
