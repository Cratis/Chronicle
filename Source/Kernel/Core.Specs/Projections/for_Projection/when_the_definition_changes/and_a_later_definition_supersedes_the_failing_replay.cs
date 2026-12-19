// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_a_later_definition_supersedes_the_failing_replay : given.a_projection_with_an_exhausted_subscription_budget
{
    readonly List<string> _started = [];
    string _laterChangeId = string.Empty;

    void Establish() => _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(
        _ => Task.FromException<DefinitionChangeReplay>(new TimeoutException()),
        call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            _started.Add(request.ChangeId);
            return Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId));
        });

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        await _silo.TimerRegistry.FireAllAsync();

        var later = _definition with { ReadModel = "the-later-read-model" };
        _laterChangeId = DefinitionChangeIdentity.For(later);
        await _grain.SetDefinition(later);
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_start_only_the_later_replay() => _started.ShouldContainOnly(_laterChangeId);
}
