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
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;
using ReplayContexts = Cratis.Chronicle.Storage.InMemory.ReadModels.ReplayContexts;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed.given;

/// <summary>
/// A projection whose read model can move to another container, with the real pipeline manager and replay handler.
/// </summary>
public class a_replay_with_a_changed_destination : for_ProjectionObserverSubscriber.given.a_subscriber_with_a_cached_pipeline
{
    protected const string ValueProperty = "value";
    protected static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    protected static readonly EventType _eventType = new("accepted-event", 1);

    protected readonly ReplayContexts _replayContexts = new();
    protected readonly IGrainFactory _grainFactory = Substitute.For<IGrainFactory>();
    protected ProjectionPipelineManager _manager;
    protected ReadModelDefinition _replacement;
    protected ReplaySink _ownerSink;
    protected ReplaySink _replacementSink;
    protected ProjectionReplayHandler _handler;
    protected ObserverDetails _replay;

    readonly IOptions<ChronicleOptions> _options = Options.Create(new ChronicleOptions());
    EngineProjection _replacementProjection;

    void Establish()
    {
        _handler = new ProjectionReplayHandler(_engineProjections, _grainFactory, _storage, _manager, _options, NullLogger<ProjectionReplayHandler>.Instance);
        _replay = new ObserverDetails(new(_key.ObserverId, _key.EventStore, _key.Namespace, _key.EventSequenceId), ObserverType.Projection)
        {
            ReplayJobId = Guid.NewGuid()
        };
    }

    void Destroy()
    {
        _ownerSink?.Dispose();
        _replacementSink?.Dispose();
    }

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
        _replacementProjection = Substitute.For<EngineProjection>();
        ConfigureProjection(_replacementProjection, _replacement);
        _factory.Create(_key.EventStore, _key.Namespace, _definition, _replacement).Returns(_replacementProjection);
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

    protected async Task ChangeReadModel()
    {
        _readModelGrain.GetDefinition().Returns(_replacement);
        _manager.EvictFor(_key.EventStore, _key.Namespace, _key.ObserverId);
        _announced.Set(_announced.Begin(), _key.EventStore, [_replacement]);
        await _manager.GetBindingFor(_key.EventStore, _key.Namespace, _replacementProjection).WaitAsync(_timeout, TimeProvider.System);
    }

    protected Task<ObserverSubscriberResult> Deliver(string value, EventSequenceNumber sequenceNumber, bool replay = true)
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)[ValueProperty] = value;
        var @event = new AppendedEvent(
            EventContext.EmptyWithEventSourceId(_key.EventSourceId) with
            {
                EventType = _eventType,
                SequenceNumber = sequenceNumber,
                ObservationState = replay ? EventObservationState.Replay : default
            },
            content);
        var context = replay
            ? new ObserverSubscriberContext(null) { Origin = ObservationOrigin.Replay, ReplayEpoch = new ReplayEpoch(_replay.ReplayJobId!.Value) }
            : new ObserverSubscriberContext(null);
        return _subscriber.OnNextPage([@event], context).WaitAsync(_timeout, TimeProvider.System);
    }

    protected string? ReadValue(InMemorySink sink) =>
        sink.Collection.TryGetValue(_key.EventSourceId.Value, out var model) &&
        ((IDictionary<string, object?>)model).TryGetValue(ValueProperty, out var value)
            ? (string?)value
            : null;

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

    protected sealed class ReplaySink(ReadModelDefinition model, ITypeFormats formats) : InMemorySink(model, formats), ISink
    {
        internal BulkWindowId WindowId { get; } = new(Guid.NewGuid());

        internal int Begins { get; private set; }

        internal int Drains { get; private set; }

        internal bool FailsToDrain { get; set; }

        internal bool FailsToBegin { get; set; }

        internal IEnumerable<Storage.Sinks.FailedPartition> FailuresWhenDrained { get; set; } = [];

        Task ISink.BeginReplay(ReplayContext context)
        {
            Begins++;
            return FailsToBegin ? Task.FromException(new TimeoutException()) : BeginReplay(context);
        }

        Task<BulkFlushResult> ISink.FlushBulk() => Task.FromResult(new BulkFlushResult(WindowId, []));

        Task<IEnumerable<Storage.Sinks.FailedPartition>> ISink.EndBulk()
        {
            if (FailsToDrain) return Task.FromException<IEnumerable<Storage.Sinks.FailedPartition>>(new TimeoutException());

            Drains++;
            return FailuresWhenDrained.Any() ? Task.FromResult(FailuresWhenDrained) : EndBulk();
        }
    }
}
