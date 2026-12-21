// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Schemas;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

/// <summary>
/// When the rebuild a sequence move requires cannot start and is left to a recommendation, the recommendation carries it:
/// a later edit under a manual policy is not turned into a replay of its own (#6935).
/// </summary>
public class and_the_event_sequence_changes_but_the_rebuild_falls_back_to_a_recommendation : given.a_projection_adding_historical_event_mappings
{
    IRecommendationsManager _recommendations;

    void Establish()
    {
        _options.Value.Returns(new ChronicleOptions { Observers = new Observers { DefinitionEvolution = DefinitionEvolutionPolicy.Manual } });
        _stored = _stored with { EventSequenceId = new EventSequenceId("inbox-the-store") };
        _stateStorage.State = _stored;
        _candidate = _candidate with { EventSequenceId = EventSequenceId.Log };
        SetObserverEventTypes([_existingEventType]);
        _recommendations = Substitute.For<IRecommendationsManager>();
        _silo.AddProbe(_ => _recommendations);
        _storage.GetEventStore(Arg.Any<EventStoreName>()).ReadModels.Get(_candidate.ReadModel).Returns(new ReadModelDefinition(
            _candidate.ReadModel,
            "read-models",
            "Read Model",
            ReadModelOwner.Client,
            ReadModelSource.User,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            []));
    }

    async Task Because()
    {
        await _grain.SetDefinition(_candidate);
        await FireUntilIdle();

        SetObserverEventTypes([_existingEventType, _addedEventType]);
        await _grain.SetDefinition(_candidate with
        {
            From = new Dictionary<EventType, FromDefinition>(_candidate.From)
            {
                [_existingEventType] = new(new Dictionary<PropertyPath, string> { ["name"] = "$event.name", ["title"] = "$event.title" }, "$eventSourceId", null)
            }
        });
        await FireUntilIdle();
    }

    [Fact] void should_not_replay_for_the_later_edit() => _startedReplays.ShouldBeEmpty();

    async Task FireUntilIdle()
    {
        for (var i = 0; i < 100 && _silo.TimerRegistry.NumberOfActiveTimers > 0; i++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }
    }
}
