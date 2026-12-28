// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;
using Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.ReadModels;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit.Sdk;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

public class and_a_whole_replay_is_open : a_subscriber_with_a_cached_pipeline
{
    const string ValueProperty = "value";
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    static readonly EventType _eventType = new("accepted-event", 1);
    static readonly ObserverSubscriberContext _replayDelivery = new(null) { Origin = ObservationOrigin.Replay };

    readonly IGrainFactory _grainFactory = Substitute.For<IGrainFactory>();
    readonly IOptions<ChronicleOptions> _options = Options.Create(new ChronicleOptions());
    readonly ReplayContexts _replayContexts = new();
    ProjectionPipelineManager _manager;
    ReadModelDefinition _replacement;
    InMemorySink _ownerSink;
    InMemorySink _replacementSink;
    ObserverSubscriberResult _delivery;

    async Task Establish()
    {
        var handler = new ProjectionReplayHandler(_engineProjections, _grainFactory, _storage, _manager, _options, NullLogger<ProjectionReplayHandler>.Instance);
        var observer = new ObserverDetails(new(_key.ObserverId, _key.EventStore, _key.Namespace, _key.EventSequenceId), ObserverType.Projection)
        {
            ReplayJobId = Guid.NewGuid()
        };
        var admission = await handler.BeginReplayFor(observer).WaitAsync(_timeout, _silo.GrainRuntime.TimeProvider);
        admission.IsSuccess.ShouldBeTrue();

        var first = await Deliver("before-announcement", 42);
        if (first.State != ObserverSubscriberState.Ok)
        {
            throw new XunitException($"First replay page returned {first.State}:{Environment.NewLine}{string.Join(Environment.NewLine, first.ExceptionMessages)}{Environment.NewLine}{first.ExceptionStackTrace}");
        }

        ReadValue(_ownerSink).ShouldEqual("before-announcement");
        var ownerPrimary = await _ownerSink.FindInPrimaryOrDefault(_key.EventSourceId).WaitAsync(_timeout, _silo.GrainRuntime.TimeProvider);
        ownerPrimary.ShouldBeNull();

        _readModelGrain.GetDefinition().Returns(_replacement);
        _manager.EvictFor(_key.EventStore, _key.Namespace, _key.ObserverId);
        _announced.Set(_announced.Begin(), _key.EventStore, [_replacement]);
    }

    async Task Because() => _delivery = await Deliver("after-announcement", 43);

    [Fact] void should_acknowledge_the_page() => _delivery.State.ShouldEqual(ObserverSubscriberState.Ok);

    [Fact] void should_deliver_only_to_the_open_replay() =>
        (ReadValue(_ownerSink), ReadValue(_replacementSink)).ShouldEqual(("after-announcement", null));

    protected override ObserverSubscriberKey GetActivationKey() => _key with { EventSourceId = ObserverSubscriberKey.AllPartitions };

    protected override JsonSchema ReadModelSchema()
    {
        var schema = new JsonSchema();
        schema.Properties["id"] = new JsonSchemaProperty("id", new JsonObject { ["type"] = "string" }, schema);
        schema.Properties[ValueProperty] = new JsonSchemaProperty(ValueProperty, new JsonObject { ["type"] = "string" }, schema);
        return schema;
    }

    protected override IProjectionPipelineManager CreateSubscriberPipelineManager()
    {
        var formats = new TypeFormats();
        _replacement = _readModel with { ContainerName = "another-container" };
        _ownerSink = new(_readModel, formats);
        _replacementSink = new(_replacement, formats);
        var namespaceStorage = _storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace);
        namespaceStorage.Sinks.GetFor(_readModel).Returns(_ownerSink);
        namespaceStorage.Sinks.GetFor(_replacement).Returns(_replacementSink);
        namespaceStorage.ReplayContexts.Returns(_replayContexts);

        var futures = Substitute.For<IProjectionFutures>();
        futures.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>([]));
        futures.ServeFuturesFromTheFullList();
        _grainFactory.GetGrain<IProjectionFutures>(Arg.Any<string>(), Arg.Any<string?>()).Returns(futures);
        var replayManager = Substitute.For<IReadModelReplayManager>();
        _grainFactory.GetGrain<IReadModelReplayManager>(Arg.Any<string>()).Returns(replayManager);

        ConfigureProjection(_projection, _readModel);
        var replacementProjection = Substitute.For<EngineProjection>();
        ConfigureProjection(replacementProjection, _replacement);
        _factory.Create(_key.EventStore, _key.Namespace, _definition, _replacement).Returns(replacementProjection);
        _engineProjections.GetCurrent(_key.EventStore, _key.Namespace, _key.ObserverId).Returns(_projection);
        _notifier.HasSubscribers().Returns(false);

        return _manager = new(
            _storage,
            _grainFactory,
            new ObjectComparer(),
            formats,
            Substitute.For<IReadModelsCompliance>(),
            _options,
            NullLoggerFactory.Instance,
            Substitute.For<IReadModelSinkProvenance>());
    }

    void Destroy()
    {
        _ownerSink?.Dispose();
        _replacementSink?.Dispose();
    }

    void ConfigureProjection(EngineProjection projection, ReadModelDefinition readModel)
    {
        var id = (ProjectionId)_key.ObserverId;
        var keys = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        projection.Identifier.Returns(id);
        projection.DefinitionFingerprint.Returns(ProjectionFactory.DefinitionFingerprintFor(_definition));
        projection.EventSequenceId.Returns(_key.EventSequenceId);
        projection.ReadModel.Returns(readModel);
        projection.Path.Returns(ProjectionPath.GetRootFor(id));
        projection.ChildrenPropertyPath.Returns(PropertyPath.Root);
        projection.ChildProjections.Returns([]);
        projection.InitialModelState.Returns(new ExpandoObject());
        projection.TargetReadModelSchema.Returns(readModel.GetSchemaForLatestGeneration());
        projection.Accepts(_eventType).Returns(true);
        projection.HasKeyResolverFor(_eventType).Returns(true);
        projection.GetKeyResolverFor(_eventType).Returns(keys.FromEventSourceId);
        projection.GetOperationTypeFor(_eventType).Returns(ProjectionOperationType.From);
        projection.When(_ => _.OnNext(Arg.Any<ProjectionEventContext>())).Do(call =>
        {
            var context = call.Arg<ProjectionEventContext>();
            context.Changeset.AddPropertiesFrom(context.Event.Content);
        });
    }

    Task<ObserverSubscriberResult> Deliver(string value, EventSequenceNumber sequenceNumber)
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)[ValueProperty] = value;
        var @event = new AppendedEvent(
            EventContext.EmptyWithEventSourceId(_key.EventSourceId) with
            {
                EventType = _eventType,
                SequenceNumber = sequenceNumber,
                ObservationState = EventObservationState.Replay
            },
            content);
        return _subscriber.OnNextPage([@event], _replayDelivery).WaitAsync(_timeout, _silo.GrainRuntime.TimeProvider);
    }

    string? ReadValue(InMemorySink sink) =>
        sink.Collection.TryGetValue(_key.EventSourceId.Value, out var model) &&
        ((IDictionary<string, object?>)model).TryGetValue(ValueProperty, out var value)
            ? (string?)value
            : null;
}
