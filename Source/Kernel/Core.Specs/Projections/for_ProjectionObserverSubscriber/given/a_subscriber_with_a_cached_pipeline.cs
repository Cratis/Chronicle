// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;
using Orleans.Core;
using Orleans.TestKit;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;
using EngineProjectionsManager = Cratis.Chronicle.Projections.Engine.IProjectionsManager;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.given;

public class a_subscriber_with_a_cached_pipeline : Specification
{
    protected TestKitSilo _silo;
    protected ProjectionObserverSubscriber _subscriber;
    protected IObserver _observer;
    protected IProjectionChangesetNotifier _notifier;
    protected ProjectionWatchGates _watchGates;
    protected IExpandoObjectConverter _expandoObjectConverter;
    protected ProjectionDefinition _definition;
    protected IProjection _projectionGrain;
    protected IStorage<ProjectionDefinition> _stateStorage;
    protected IProjectionPipelineManager _pipelines;
    protected IProjectionFactory _factory;
    protected EngineProjectionsManager _engineProjections;
    protected Storage.IStorage _storage;
    protected EngineProjection _projection;
    protected IProjectionPipeline _cachedPipeline;
    protected IProjectionPipeline _refreshedPipeline;
    protected IProjectionPipeline _returnedPipeline;
    protected readonly ObserverSubscriberKey _key = new("the-projection", "the-store", "the-namespace", EventSequenceId.Log, "the-partition", string.Empty);

    async Task Establish()
    {
        var silo = _silo = new TestKitSilo();
        _definition = CreateDefinition();
        _stateStorage = Substitute.For<IStorage<ProjectionDefinition>>();
        _stateStorage.State = _definition;
        silo.Options.StorageFactory = _ => _stateStorage;

        _projectionGrain = Substitute.For<IProjection>();
        _projectionGrain.GetDefinition().Returns(DefinitionAtActivation());
        silo.AddProbe(_ => _projectionGrain);
        _observer = Substitute.For<IObserver>();
        silo.AddProbe(_ => _observer);
        _notifier = Substitute.For<IProjectionChangesetNotifier>();
        _notifier.HasSubscribers().Returns(true);
        silo.AddProbe(_ => _notifier);
        _watchGates = new ProjectionWatchGates();
        silo.AddService<IProjectionWatchGates>(_watchGates);

        var readModel = new ReadModelDefinition(
            _definition.ReadModel,
            "the-model",
            "The model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = ReadModelSchema() },
            []);
        var readModelGrain = Substitute.For<IReadModel>();
        readModelGrain.GetDefinition().Returns(readModel);
        silo.AddProbe(_ => readModelGrain);

        _storage = Substitute.For<Storage.IStorage>();
        _storage.GetEventStore(_key.EventStore).EventTypes.GetLatestForAllEventTypes().Returns([]);
        _storage.GetEventStore(_key.EventStore).Projections.Has(_key.ObserverId).Returns(true);
        _storage.GetEventStore(_key.EventStore).Projections.Get(_key.ObserverId).Returns(_definition);
        silo.AddService(_storage);
        _expandoObjectConverter = silo.AddService(Substitute.For<IExpandoObjectConverter>());
        _factory = Substitute.For<IProjectionFactory>();
        _projection = Substitute.For<EngineProjection>();
        _projection.ReadModel.Returns(readModel);

        // The subscriber skips an event the current definition does not take part in, so a substitute left at
        // its default of false would silently skip everything. Specifications about skipping override this.
        _projection.Accepts(Arg.Any<EventType>()).Returns(true);
        _factory.Create(_key.EventStore, _key.Namespace, Arg.Any<ProjectionDefinition>(), readModel).Returns(_projection);
        silo.AddService(_factory);
        _engineProjections = Substitute.For<EngineProjectionsManager>();
        silo.AddService(_engineProjections);

        _cachedPipeline = Substitute.For<IProjectionPipeline>();
        _refreshedPipeline = Substitute.For<IProjectionPipeline>();
        StoreThroughHandle(_cachedPipeline);
        StoreThroughHandle(_refreshedPipeline);
        _pipelines = Substitute.For<IProjectionPipelineManager>();
        var cached = true;
        _pipelines.When(_ => _.EvictFor(_key.EventStore, _key.Namespace, _key.ObserverId)).Do(_ => cached = false);
        _pipelines.GetFor(_key.EventStore, _key.Namespace, _projection).Returns(_ =>
        {
            _returnedPipeline = cached ? _cachedPipeline : _refreshedPipeline;
            return _returnedPipeline;
        });
        silo.AddService(_pipelines);
        silo.AddService(CreateTimeProvider());
        if (CreateLogger() is { } logger) silo.AddService(logger);

        var referenceRuntime = Substitute.For<IGrainReferenceRuntime>();
        referenceRuntime.Cast(Arg.Any<IAddressable>(), typeof(INotifyProjectionDefinitionsChanged))
            .Returns(Substitute.For<INotifyProjectionDefinitionsChanged>());
        var activation = (TestGrainActivationContext)silo.GetOrAddGrainContext<ProjectionObserverSubscriber>(IdSpan.Create(_key.ToString()));
        var sharedReference = new GrainReferenceShared(activation.GrainId.Type, default, 0, referenceRuntime, default, null!, null!, silo.ServiceProvider);
        activation.GrainReference = Substitute.For<GrainReference>(sharedReference, activation.GrainId.Key);
        _subscriber = await silo.CreateGrainAsync<ProjectionObserverSubscriber>(_key.ToString());
        _pipelines.ClearReceivedCalls();
        _factory.ClearReceivedCalls();
        _engineProjections.ClearReceivedCalls();
    }

    /// <summary>
    /// A live delivery asks for stored writes, so a substitute answers it as it answers any other delivery.
    /// </summary>
    /// <param name="pipeline">The substituted pipeline.</param>
    protected static void StoreThroughHandle(IProjectionPipeline pipeline) =>
        pipeline.HandleAndStore(Arg.Any<AppendedEvent>()).Returns(call => pipeline.Handle(call.Arg<AppendedEvent>()));

    protected virtual TimeProvider CreateTimeProvider() => TimeProvider.System;

    protected virtual ILogger<ProjectionObserverSubscriber>? CreateLogger() => null;

    protected virtual ProjectionDefinition DefinitionAtActivation() => _definition;

    protected virtual JsonSchema ReadModelSchema() => new();

    static ProjectionDefinition CreateDefinition() => new(
        ProjectionOwner.Client,
        EventSequenceId.Log,
        "the-projection",
        "the-model",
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
