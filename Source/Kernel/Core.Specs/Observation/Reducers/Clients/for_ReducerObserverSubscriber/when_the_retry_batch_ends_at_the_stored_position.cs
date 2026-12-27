// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using NSubstitute.ClearExtensions;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber;

public class when_the_retry_batch_ends_at_the_stored_position : given.a_subscriber_with_a_cached_pipeline
{
    ObserverSubscriberResult _result;
    string _destination;

    void Establish()
    {
        var definition = new ReadModelDefinition(
            "counter", "Counters", "Counter", ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Reducer, "counter-reducer",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { { (ReadModelGeneration)1, new JsonSchema() } }, []);
        var sink = Substitute.For<ISink>();
        var stored = new ExpandoObject();
        sink.FindOrDefault((Key)"the-partition").Returns(stored);
        _destination = RetryPosition.DestinationOf(definition);
        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), stored).Returns(stored);
        var pipeline = new ReducerPipeline(definition, sink, new ObjectComparer(), compliance, _key.EventStore, _key.Namespace, () => Task.CompletedTask);
        _pipelineFactory.Create(_key.EventStore, _key.Namespace, Arg.Any<ReducerDefinition>()).Returns(pipeline);
        _clock.Advance(ReducerObserverSubscriber.PipelineRefreshInterval);
        _mediator.ClearSubstitute();
        _mediator.When(mediator => mediator.OnNext(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReduceOperation>(), Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call => call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(new(ObserverSubscriberResult.Ok(12UL), null)));
    }

    async Task Because() => _result = await _subscriber.OnNext(
        "the-partition",
        [AppendedEvent.EmptyWithEventSequenceNumber(10UL), AppendedEvent.EmptyWithEventSequenceNumber(11UL), AppendedEvent.EmptyWithEventSequenceNumber(12UL)],
        new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" })
        {
            Origin = ObservationOrigin.CatchUp,
            RetriesFailedPartition = true,
            RetryPosition = 12UL,
            RetryPositionDestination = _destination
        });

    [Fact] void should_fail_at_the_first_event_of_the_batch()
    {
        _result.State.ShouldEqual(ObserverSubscriberState.Failed);
        _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
        (EventSequenceNumber, EventSequenceNumber)? expectedRefusal = (10UL, 12UL);
        _result.RefusedRetry.ShouldEqual(expectedRefusal);
    }
}
