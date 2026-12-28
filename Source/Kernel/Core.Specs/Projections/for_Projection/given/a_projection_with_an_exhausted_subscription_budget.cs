// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;
using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Projections.for_Projection.given;

public class a_projection_with_an_exhausted_subscription_budget : a_projection_grain_with_replay_on_definition_change
{
    protected readonly EventStoreName _eventStore = "the-event-store";
    protected readonly EventStoreNamespaceName _namespace = "the-projection-namespace";
    protected IRecommendationsManager _recommendations;
    protected IReadModelDefinitionsStorage _readModelDefinitions;
    protected ReadModelDefinition _readModelDefinition;
    protected string? _managerIdentity;

    void Establish()
    {
        _namespaces.GetAll().Returns([_namespace]);

        EventType currentEvent = new("current-event", EventTypeGeneration.First);
        _definition = _definition with
        {
            EventSequenceId = "the-projection-sequence",
            From = new Dictionary<EventType, FromDefinition>
            {
                [currentEvent] = new(new Dictionary<PropertyPath, string>(), "$eventSourceId", null)
            }
        };
        _startedReplays = DefinitionChangeReplayStub.SubscribedWith(_observer, [new("previous-event", EventTypeGeneration.First)]);
        var projection = Engine.ProjectionSubstitutes.ReleasingEventsAsStored(Substitute.For<EngineProjection>());
        projection.EventTypes.Returns([currentEvent]);

        _readModelDefinition = for_ProjectionsManager.given.a_projections_manager_grain.CreateReadModelDefinition(_definition.ReadModel) with
        {
            Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new() }
        };
        var readModel = Substitute.For<IReadModel>();
        readModel.GetDefinition().Returns(_readModelDefinition);
        _silo.AddProbe(_ => readModel);
        _projectionFactory.Create(_eventStore, _namespace, _definition, _readModelDefinition).Returns(projection);
        _readModelDefinitions = _storage.GetEventStore(_eventStore).ReadModels;
        _readModelDefinitions.GetAll().Returns([_readModelDefinition]);
        _readModelDefinitions.Get(_definition.ReadModel).Returns(_readModelDefinition);

        _recommendations = Substitute.For<IRecommendationsManager>();
        _silo.AddProbe<IRecommendationsManager>(identity =>
        {
            _managerIdentity = identity.ToString();
            return _recommendations;
        });
    }

    protected async Task ReachTheLastSubscriptionCheck()
    {
        await _grain.SetDefinition(_definition);
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }
    }

    protected void ShouldHaveScopedLog(LogLevel level, Exception exception)
    {
        var log = _projectionLogger.Entries.Single(_ => _.Level == level && (level == LogLevel.Error || _.Exception is not null));
        Assert.Same(exception, log.Exception);
        var fields = log.State.ToDictionary(_ => _.Key, _ => _.Value, StringComparer.Ordinal);
        fields["Identifier"].ShouldEqual(_definition.Identifier);
        fields["EventStore"].ShouldEqual(_eventStore);
        fields["Namespace"].ShouldEqual(_namespace);
    }
}
