// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_projection_factory_fails_during_retry_position_capture : given.an_ordinary_failed_partition_retry
{
    async Task Establish()
    {
        await PrepareProjectionRetry(_partition);
        _projectionFactory.Create(_observerKey.EventStore, _observerKey.Namespace, _projectionDefinition, _readModel)
            .Returns(Task.FromException<EngineProjection>(new InvalidOperationException()));
        _projectionDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(_failedAt));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    [Fact] async Task should_deliver_the_failed_event_without_a_retry_position()
    {
        await _projectionFactory.Received(1).Create(_observerKey.EventStore, _observerKey.Namespace, _projectionDefinition, _readModel);
        await _projectionDelivery.Received(1).OnNext(
            _partition,
            Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == _failedAt),
            Arg.Is<ObserverSubscriberContext>(context => context.RetriesFailedPartition == true && context.RetryPosition == null));
    }
}
