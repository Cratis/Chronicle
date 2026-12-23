// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_delivery_is_not_sampled : given.a_traced_observer
{
    ObserverSubscriberContext _received;

    protected override ActivitySamplingResult Sampling => ActivitySamplingResult.AllData;

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                _received = call.Arg<ObserverSubscriberContext>();
                return ObserverSubscriberResult.Ok(44UL);
            });
    }

    async Task Because() => await _observer.Handle("partition-1", [AppendedEvent.EmptyWithEventType(_eventType) with
    {
        Context = AppendedEvent.Empty.Context with { SequenceNumber = 44UL }
    }]);

    [Fact] void should_omit_the_parent() => _received.TraceParent.ShouldBeNull();
}
