// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

/// <summary>
/// A projection that moves from its own inbox to the event log inherits a position numbered in the inbox (#6935).
/// Only a rebuild from the start of the event log is correct, so no policy may leave it to a recommendation.
/// </summary>
public class and_the_event_sequence_changes : given.a_projection_adding_historical_event_mappings
{
    const string Inbox = "inbox-the-store";

    void Establish()
    {
        _stored = _stored with { EventSequenceId = new EventSequenceId(Inbox) };
        _stateStorage.State = _stored;
        _candidate = _candidate with { EventSequenceId = EventSequenceId.Log };
    }

    [Theory]
    [InlineData(DefinitionEvolutionPolicy.Automatic)]
    [InlineData(DefinitionEvolutionPolicy.PartialOnly)]
    [InlineData(DefinitionEvolutionPolicy.Manual)]
    async Task should_rebuild_the_projection_on_the_new_sequence(DefinitionEvolutionPolicy policy)
    {
        UsePolicy(policy);

        await _grain.SetDefinition(_candidate);
        await _silo.TimerRegistry.FireAllAsync();

        _startedReplays.Count.ShouldEqual(1);
        ShouldOnlyHaveAskedTheObserverOnTheEventLog();
    }

    [Theory]
    [InlineData(DefinitionEvolutionPolicy.PartialOnly)]
    [InlineData(DefinitionEvolutionPolicy.Manual)]
    async Task should_still_rebuild_when_edited_again_before_the_rebuild_starts(DefinitionEvolutionPolicy policy)
    {
        UsePolicy(policy);
        var edited = _candidate with
        {
            From = new Dictionary<EventType, FromDefinition>(_candidate.From)
            {
                [_existingEventType] = new(new Dictionary<PropertyPath, string> { ["name"] = "$event.name", ["title"] = "$event.title" }, "$eventSourceId", null)
            }
        };

        await _grain.SetDefinition(_candidate);
        await _grain.SetDefinition(edited);
        await _silo.TimerRegistry.FireAllAsync();

        _startedReplays.ShouldContainOnly(DefinitionChangeIdentity.For(edited));
        ShouldOnlyHaveAskedTheObserverOnTheEventLog();
    }

    void UsePolicy(DefinitionEvolutionPolicy policy) =>
        _options.Value.Returns(new ChronicleOptions { Observers = new Observers { DefinitionEvolution = policy } });

    void ShouldOnlyHaveAskedTheObserverOnTheEventLog()
    {
        _observerIdentities.ShouldNotBeEmpty();
        _observerIdentities.TrueForAll(identity => identity.Contains(EventSequenceId.Log.Value) && !identity.Contains(Inbox)).ShouldBeTrue();
    }
}
