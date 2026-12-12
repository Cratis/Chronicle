// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.for_ProductionEventsInRehearsals;

public class when_delivering_to_a_projection : given.a_rehearsal_batch
{
    IProjectionObserverSubscriber _subscriber;
    IEnumerable<AppendedEvent> _delivered;

    void Establish()
    {
        _subscriber = Substitute.For<IProjectionObserverSubscriber>();
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Do<IEnumerable<AppendedEvent>>(_ => _delivered = _.ToArray()), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(6UL));
    }

    async Task Because()
    {
        using var telemetry = new subscriber_call_measurements();
        await _subscriber.OnNextWithin(TimeSpan.FromSeconds(5), "order-1", _batch, new(null), telemetry.Measurement, CancellationToken.None);
    }

    [Fact] void should_deliver_production_s_events_and_the_rehearsal_s_in_order() => _delivered.ShouldContainOnly(_batch);
}
