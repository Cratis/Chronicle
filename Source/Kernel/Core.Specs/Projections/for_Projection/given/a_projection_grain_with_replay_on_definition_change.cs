// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_Projection.given;

public class a_projection_grain_with_replay_on_definition_change : Specification
{
    protected Projection _grain;
    protected TestKitSilo _silo;
    protected ProjectionDefinition _definition;
    protected Storage.IStorage _storage;
    protected INamespaces _namespaces;
    protected Observation.IObserver _observer;
    protected List<string> _startedReplays;
    protected readonly Cratis.Chronicle.given.CapturingLogger<Projection> _projectionLogger = new();
    protected IProjectionFactory _projectionFactory;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        _silo.AddService<ILogger<Projection>>(_projectionLogger);

        var definitionComparer = Substitute.For<IProjectionDefinitionComparer>();
        definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Different);
        _silo.AddService(definitionComparer);

        _projectionFactory = Substitute.For<IProjectionFactory>();
        _silo.AddService(_projectionFactory);
        _silo.AddService(Substitute.For<IObjectComparer>());

        _storage = Substitute.For<Storage.IStorage>();
        _storage.GetEventStore(Arg.Any<EventStoreName>()).ReadModels.GetAll().Returns([]);
        _silo.AddService(_storage);

        _silo.AddService(Options.Create(new ChronicleOptions
        {
            Observers = new Observers { DefinitionEvolution = DefinitionEvolutionPolicy.Automatic }
        }));

        _namespaces = Substitute.For<INamespaces>();
        _namespaces.GetAll().Returns([EventStoreNamespaceName.Default]);
        _silo.AddProbe(_ => _namespaces);

        // By default the observer is already subscribed with the event types the projection takes part in.
        _observer = Substitute.For<Observation.IObserver>();
        _startedReplays = DefinitionChangeReplayStub.SubscribedWith(_observer, []);
        _silo.AddProbe(_ => _observer);

        _definition = CreateDefinition("the-read-model");

        // ProjectionDefinition has no parameterless constructor, so the test silo cannot materialize
        // an initial state on its own. Seed the storage with the definition the grain starts out with.
        var stateStorage = Substitute.For<IStorage<ProjectionDefinition>>();
        stateStorage.State = CreateDefinition("the-previous-read-model");
        _silo.Options.StorageFactory = _ => stateStorage;

        _grain = await _silo.CreateGrainAsync<Projection>(new ProjectionKey("the-projection", "the-event-store").ToString());
    }

    static ProjectionDefinition CreateDefinition(string readModel) => new(
        ProjectionOwner.Client,
        EventSequenceId.Log,
        "the-projection",
        readModel,
        true,
        true,
        new JsonObject(),
        new Dictionary<EventType, FromDefinition>(),
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>(),
        [],
        new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
        new Dictionary<EventType, RemovedWithDefinition>(),
        new Dictionary<EventType, RemovedWithJoinDefinition>());
}
