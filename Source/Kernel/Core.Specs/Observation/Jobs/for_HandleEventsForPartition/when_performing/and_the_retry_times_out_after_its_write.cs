// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_retry_times_out_after_its_write : given.a_performing_job_step
{
    ISink _sink;
    LastHandledPosition _position;
    ObserverSubscriberContext _resumedDelivery;

    async Task Establish()
    {
        var key = _performState.ObserverKey;
        var partition = _performState.Partition;
        var eventStore = _storage.GetEventStore(key.EventStore);
        var readModel = new ReadModelDefinition(
            "counter", "Counters", "Counter", ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Reducer, "reducer",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new() }, []);
        var definition = new ReducerDefinition(key.ObserverId.Value, key.EventSequenceId, [], readModel.Identifier, true, []);
        eventStore.Reducers.Has(definition.Identifier).Returns(true);
        eventStore.Reducers.Get(definition.Identifier).Returns(definition);
        var model = Substitute.For<IReadModel>();
        model.GetDefinition().Returns(readModel);
        _silo.AddProbe<IReadModel>(_ => model);
        _sink = Substitute.For<ISink>();
        eventStore.GetNamespace(key.Namespace).Sinks.GetFor(readModel).Returns(_sink);
        _position = LastHandledPosition.NoRow;
        _sink.GetLastHandledPosition(partition).Returns(_ => _position);

        var subscription = (await _observer.GetSubscription()) with { SubscriberType = typeof(IReducerObserverSubscriber) };
        _observer.GetSubscription().Returns(subscription);
        _jobStep.SetupForTesting(_observer, _observerSubscriber, partition, subscription);
        _jobStep.TransientRetryDelay = TimeSpan.Zero;
        var storage = eventStore.GetNamespace(key.Namespace).GetEventSequence(key.EventSequenceId);
        storage.GetRange(default, default, default!, default!, default, default).ReturnsForAnyArgs(_ =>
        {
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(12UL)]);
            cursor.MoveNext().Returns(true, false);
            return Task.FromResult(cursor);
        });
    }

    async Task Because()
    {
        _performState.RetriesFailedPartition = true;
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(_ =>
        {
            _position = LastHandledPosition.At(12UL);
            return Task.FromException<ObserverSubscriberResult>(new TimeoutException("The reply was not received"));
        });
        var failed = await _jobStep.InvokePerformStep(_performState);
        failed.TryGetResult(out var attempted).ShouldBeTrue();
        attempted!.TryGetError(out _).ShouldBeTrue();

        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(call =>
        {
            _resumedDelivery = call.Arg<ObserverSubscriberContext>();
            return ObserverSubscriberResult.Ok(12UL);
        });
        var retried = await _jobStep.InvokePerformStep(new HandleEventsForPartitionState
        {
            ObserverKey = _performState.ObserverKey,
            Partition = _performState.Partition,
            StartEventSequenceNumber = _performState.StartEventSequenceNumber,
            EndEventSequenceNumber = _performState.EndEventSequenceNumber,
            EventObservationState = _performState.EventObservationState,
            RetriesFailedPartition = _performState.RetriesFailedPartition,
            RetryPositionCaptured = _stateStorage.State.RetryPositionCaptured,
            RetryPositionDestination = _stateStorage.State.RetryPositionDestination,
            RetryPosition = _stateStorage.State.RetryPosition
        });
        retried.TryGetResult(out var stepResult).ShouldBeTrue();
        stepResult!.TryGetFullResult<HandleEventsForPartitionResult>(out var result, out _, new JsonSerializerOptions()).ShouldBeTrue();
        result!.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)12UL);
    }

    [Fact] async Task should_not_read_the_position_written_by_the_first_delivery() =>
        await _sink.Received(1).GetLastHandledPosition(_performState.Partition);

    [Fact] void should_redeliver_with_the_saved_absence_rather_than_its_own_position()
    {
        _resumedDelivery.RetryPositionDestination.ShouldEqual(_stateStorage.State.RetryPositionDestination);
        _resumedDelivery.RetryPositionDestination.ShouldNotBeNull();
        _resumedDelivery.RetryPosition.ShouldBeNull();
    }
}
