// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_only_tags_change_before_the_replay_timer_fires : given.a_projection_with_a_queued_structural_replay
{
    async Task Establish()
    {
        _definition = _definition with { Tags = ["Reporting"] };
        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        await _grain.SetDefinition(_definition with { Tags = ["Analytics"] });
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_start_only_the_original_replay() => _startedReplays.Single().ShouldEqual(DefinitionChangeIdentity.For(_definition));

    [Fact] void should_not_log_the_change_as_superseded() => LoggedSupersededChange().ShouldBeFalse();
}
