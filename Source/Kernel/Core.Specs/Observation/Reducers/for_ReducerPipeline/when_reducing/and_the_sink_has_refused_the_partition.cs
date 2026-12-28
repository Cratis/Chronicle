// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing;

public class and_the_sink_has_refused_the_partition : given.all_dependencies
{
    readonly FailedPartition _refusal = new(EventSourceIdValue, 0UL) { IsRefusalOnly = true };
    ReducerPipeline _namedPipeline;
    SinkEvent _sinkEvent;
    Exception? _error;
    bool _clientWasCalled;

    void Establish()
    {
        _sinkEvent = Substitute.For<SinkEvent>((Key)EventSourceIdValue, EventSequenceNumber.First);
        _sinkEvent.IsRefused.Returns(true);
        _sinkEvent.End().Returns(_refusal);
        _sink.BeginEvent(Arg.Any<ProjectionId>(), Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<bool>())
            .Returns(_ => ValueTask.FromResult<SinkEvent?>(_sinkEvent));
        _namedPipeline = new ReducerPipeline(
            _readModelDefinition,
            _sink,
            _objectComparer,
            new ReadModelsCompliance(_complianceManager, _expandoObjectConverter),
            EventStore,
            EventStoreNamespace,
            () => Task.CompletedTask,
            owner: "the-reducer");
    }

    async Task Because() => _error = await Catch.Exception(() => _namedPipeline.Reduce(CreateContext(EventSourceIdValue), Reduce));

    [Fact] void should_report_the_refusal() => ((ReducerSinkWriteFailed)_error!).FailedPartitions.ShouldContainOnly([_refusal]);
    [Fact] void should_not_call_the_client() => _clientWasCalled.ShouldBeFalse();
    [Fact] void should_close_the_event() => _sinkEvent.Received().Dispose();

    Task<ReducerSubscriberResult> Reduce(IEnumerable<AppendedEvent> events, ExpandoObject? initial)
    {
        _clientWasCalled = true;
        return CreateReducer(null)(events, initial);
    }
}
