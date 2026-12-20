// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

/// <summary>
/// A projection that moves from its own inbox to the event log inherits a position numbered in the inbox (#6935).
/// Only a rebuild from the start of the event log is correct, so no policy may leave it to a recommendation.
/// </summary>
public class and_the_event_sequence_changes : given.a_projection_adding_historical_event_mappings
{
    void Establish()
    {
        _stored = _stored with { EventSequenceId = new EventSequenceId("inbox-the-store") };
        _stateStorage.State = _stored;
        _candidate = _candidate with { EventSequenceId = EventSequenceId.Log };
    }

    [Theory]
    [InlineData(DefinitionEvolutionPolicy.Automatic)]
    [InlineData(DefinitionEvolutionPolicy.PartialOnly)]
    [InlineData(DefinitionEvolutionPolicy.Manual)]
    async Task should_rebuild_the_projection(DefinitionEvolutionPolicy policy)
    {
        _options.Value.Returns(new ChronicleOptions { Observers = new Observers { DefinitionEvolution = policy } });

        await _grain.SetDefinition(_candidate);
        await _silo.TimerRegistry.FireAllAsync();

        _startedReplays.Count.ShouldEqual(1);
    }
}
