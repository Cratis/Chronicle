// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating.given;

public class a_pipeline_with_an_every_event_key_from_content : a_projection_with_payload_every_mappings
{
    protected readonly CapturingLogger<ProjectionPipelineManager> _pipelineLogger = new();
    protected InMemorySink _sink;
    protected IProjectionFutures _futures;
    protected IProjectionPipeline _pipeline;

    async Task Establish()
    {
        _definition = _definition.WithoutFrom().WithoutChildren().WithEveryProperty("total", "$add(amount)");
        _definition = _definition with
        {
            SubscribesToAllEvents = true,
            FromEvery = _definition.FromEvery with { Key = "account" }
        };
        _sink = new InMemorySink(_readModel, new TypeFormats());
        _futures = Substitute.For<IProjectionFutures>();
        _futures.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>([]));
        _futures.ServeFuturesFromTheFullList();
        _projection = await _factory.Create(_eventStore, _namespace, _definition, _readModel, []);
        _pipeline = await CreatePipeline();
        _futures.ClearReceivedCalls();
    }

    protected Task Handle(EventType eventType, ulong sequenceNumber, params (string Name, object? Value)[] properties)
    {
        var content = new ExpandoObject();
        foreach (var (name, value) in properties)
        {
            ((IDictionary<string, object?>)content)[name] = value;
        }

        return _pipeline.Handle(new AppendedEvent(
            EventContext.EmptyWithEventSourceId("source") with { EventType = eventType, SequenceNumber = sequenceNumber },
            content));
    }

    protected IDictionary<string, object?> RowFor(string key) => _sink.Collection[key];

    async Task<IProjectionPipeline> CreatePipeline()
    {
        var storage = Substitute.For<IStorage>();
        var namespaceStorage = storage.GetEventStore(_eventStore).GetNamespace(_namespace);
        namespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(_eventSequenceStorage);
        namespaceStorage.Sinks.GetFor(_readModel).Returns(_sink);
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IProjectionFutures>(Arg.Any<string>(), Arg.Any<string?>()).Returns(_futures);
        var loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(_pipelineLogger);
        var manager = new ProjectionPipelineManager(
            storage,
            grainFactory,
            new ObjectComparer(),
            new TypeFormats(),
            Substitute.For<IReadModelsCompliance>(),
            Options.Create(new ChronicleOptions()),
            loggerFactory,
            Substitute.For<IReadModelSinkProvenance>());
        return await manager.GetFor(_eventStore, _namespace, _projection);
    }

    void Destroy() => _sink.Dispose();
}
