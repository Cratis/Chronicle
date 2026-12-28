// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_an_ordinary_failed_partition_retry_is_refused : given.an_ordinary_failed_partition_retry
{
    async Task Establish()
    {
        await PrepareProjectionRetry(_partition);
        var subscriber = await ActivateSubscriber();
        _projectionDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => subscriber.OnNext(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<ObserverSubscriberContext>()));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    [Fact] Task should_park_the_projection_at_the_refused_event() => ShouldParkRefusedRetry(_projectionDelivery);
}
