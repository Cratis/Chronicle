// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_ProductionEventsInRehearsals;

public class when_delivering_only_production_s_events_to_a_reactor : given.a_rehearsal_batch
{
    IReactorObserverSubscriber _subscriber;
    ObserverSubscriberResult _result;

    void Establish() => _subscriber = Substitute.For<IReactorObserverSubscriber>();

    async Task Because()
    {
        using var telemetry = new subscriber_call_measurements();
        _result = await _subscriber.OnNextWithin(TimeSpan.FromSeconds(5), "order-1", [_batch[0], _batch[2]], new(null), telemetry.Measurement, CancellationToken.None);
    }

    [Fact] void should_not_call_the_reactor() => _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_count_the_events_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(new EventSequenceNumber(6UL));
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
