// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating.given;

public class a_keyed_projection_pipeline : a_projection_with_payload_every_mappings
{
    protected readonly CapturingLogger<ProjectionPipelineManager> _pipelineLogger = new();
    protected InMemorySink _sink;
    protected IProjectionFutures _futures;
    protected IProjectionPipeline _pipeline;

    protected Task Start(ReadModelDefinition? storageModel = null, IEnumerable<EventTypeSchema>? eventTypeSchemas = null)
    {
        _sink = new InMemorySink(storageModel ?? _readModel, new TypeFormats());
        return StartWithSink(_sink, Substitute.For<IReadModelsCompliance>(), eventTypeSchemas);
    }

    protected async Task StartWithSink(ISink sink, IReadModelsCompliance compliance, IEnumerable<EventTypeSchema>? eventTypeSchemas = null)
    {
        _futures = Substitute.For<IProjectionFutures>();
        _futures.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>([]));
        _futures.ServeFuturesFromTheFullList();
        _projection = await _factory.Create(_eventStore, _namespace, _definition, _readModel, eventTypeSchemas ?? []);
        _pipeline = await CreatePipeline(sink, compliance);
        _futures.ClearReceivedCalls();
    }

    protected Task Handle(EventType eventType, ulong sequenceNumber, params (string Name, object? Value)[] properties) =>
        _pipeline.Handle(Event(eventType, sequenceNumber, "source", properties));

    protected static AppendedEvent Event(EventType eventType, ulong sequenceNumber, EventSourceId source, params (string Name, object? Value)[] properties)
    {
        var content = new ExpandoObject();
        foreach (var (name, value) in properties)
        {
            ((IDictionary<string, object?>)content)[name] = value;
        }

        return new AppendedEvent(
            EventContext.EmptyWithEventSourceId(source) with { EventType = eventType, SequenceNumber = sequenceNumber },
            content);
    }

    protected IDictionary<string, object?> RowFor(string key) => _sink.Collection[key];

    async Task<IProjectionPipeline> CreatePipeline(ISink sink, IReadModelsCompliance compliance)
    {
        var storage = Substitute.For<IStorage>();
        var namespaceStorage = storage.GetEventStore(_eventStore).GetNamespace(_namespace);
        namespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(_eventSequenceStorage);
        namespaceStorage.Sinks.GetFor(_readModel).Returns(sink);
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IProjectionFutures>(Arg.Any<string>(), Arg.Any<string?>()).Returns(_futures);
        var loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(_pipelineLogger);
        var manager = new ProjectionPipelineManager(
            storage,
            grainFactory,
            new ObjectComparer(),
            new TypeFormats(),
            compliance,
            Options.Create(new ChronicleOptions()),
            loggerFactory,
            Substitute.For<IReadModelSinkProvenance>());
        return await manager.GetFor(_eventStore, _namespace, _projection);
    }

    void Destroy() => _sink?.Dispose();
}
