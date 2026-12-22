// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_the_subscriber_is_internal : given.a_client_without_page_delivery
{
    [Theory]
    [InlineData(typeof(IProjectionObserverSubscriber), false)]
    [InlineData(typeof(ICollapsingProjectionObserverSubscriber), false)]
    [InlineData(typeof(IPatternCaptureSubscriber), false)]
    [InlineData(typeof(Reactors.Kernel.IReactorObserverSubscriber<Reactors.Kernel.Reactor>), false)]
    [InlineData(typeof(IEventStoreSubscriptionObserverSubscriber), true)]
    public async Task should_not_release_the_events_for_delivery(Type subscriberType, bool strict)
    {
        Deliver(subscriberType, EventOfSize(1));

        await _jobStep.InvokePerformStep(_performState);

        await _eventCompliance.DidNotReceive().ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>());
        if (strict)
        {
            await _eventCompliance.Received().ReleaseStrict(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>());
            return;
        }

        await _eventCompliance.Received().Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>());
    }
}
