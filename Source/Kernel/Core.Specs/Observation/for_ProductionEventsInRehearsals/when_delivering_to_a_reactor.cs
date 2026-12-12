// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_ProductionEventsInRehearsals;

public class when_delivering_to_a_reactor : given.a_rehearsal_batch
{
    IReactorObserverSubscriber _subscriber;
    IEnumerable<AppendedEvent> _delivered;
    ObserverSubscriberResult _result;

    void Establish()
    {
        _subscriber = Substitute.For<IReactorObserverSubscriber>();
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Do<IEnumerable<AppendedEvent>>(_ => _delivered = _.ToArray()), Arg.Any<ObserverSubscriberContext>())
            .Returns(_ => ObserverSubscriberResult.Ok(_delivered.Last().Context.SequenceNumber));
    }

    async Task Because()
    {
        using var telemetry = new subscriber_call_measurements();
        _result = await _subscriber.OnNextWithin(TimeSpan.FromSeconds(5), "order-1", _batch, new(null), telemetry.Measurement, CancellationToken.None);
    }

    [Fact] void should_deliver_only_the_rehearsal_s_own_events() => _delivered.ShouldContainOnly([_batch[1]]);
    [Fact] void should_count_the_whole_batch_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(new EventSequenceNumber(6UL));
}
