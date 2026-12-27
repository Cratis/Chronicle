// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_read_model_moves_to_another_sink.given;

/// <summary>
/// A subscriber whose pipeline writes to the read model's first sink. The factory builds a pipeline for the sink the read model
/// has at that moment, like the real one does.
/// </summary>
public class a_subscriber_that_has_handled_an_event : for_ReducerObserverSubscriber.given.a_subscriber_with_a_cached_pipeline
{
    protected static readonly ReadModelDefinition _former = ReadModels.for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("the-model", "The model");
    protected static readonly ReadModelDefinition _moved = _former with { Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.SQL) { Name = "reporting" } };
    protected bool _hasMoved;

    async Task Establish()
    {
        _firstPipeline.ReadModel.Returns(_former);
        _secondPipeline.ReadModel.Returns(_moved);
        _pipelineFactory.Create(_key.EventStore, _key.Namespace, Arg.Any<ReducerDefinition>()).Returns(_ => _hasMoved ? _secondPipeline : _firstPipeline);
        await Deliver(ObservationOrigin.Live);
        _firstPipeline.ClearReceivedCalls();
        _pipelineFactory.ClearReceivedCalls();
    }

    protected void Move()
    {
        _hasMoved = true;
        Announce(_moved);
    }

    protected void Announce(ReadModelDefinition definition) => _announced.Set(_announced.Begin(), _key.EventStore, [definition]);

    protected Task Deliver(ObservationOrigin origin) => _subscriber.OnNext(
        "the-partition",
        [AppendedEvent.EmptyWithEventType(new EventType("the-event", 1))],
        new ObserverSubscriberContext(new ConnectedClient()) { Origin = origin });
}
