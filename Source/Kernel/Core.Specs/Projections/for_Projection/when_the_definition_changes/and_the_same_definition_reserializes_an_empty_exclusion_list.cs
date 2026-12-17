// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_same_definition_reserializes_an_empty_exclusion_list : given.a_projection_with_a_queued_structural_replay
{
    async Task Establish()
    {
        _definition = _definition with { SubscribesToAllEvents = true, NoAutoMapProperties = null, Tags = ["Reporting"] };
        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        await _grain.SetDefinition(_definition with { NoAutoMapProperties = [], Tags = ["Analytics"] });
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_start_only_the_original_replay() => _startedReplays.Single().ShouldEqual(DefinitionChangeIdentity.For(_definition));
}
