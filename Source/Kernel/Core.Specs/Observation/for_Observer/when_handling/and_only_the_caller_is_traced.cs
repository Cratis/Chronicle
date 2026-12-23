// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_only_the_caller_is_traced : given.an_observer_with_subscription_for_specific_event_type
{
    ObserverSubscriberContext _received;

    void Establish() =>
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                _received = call.Arg<ObserverSubscriberContext>();
                return ObserverSubscriberResult.Ok(44UL);
            });

    async Task Because()
    {
        using var caller = new Activity("caller")
            .SetParentId(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded)
            .Start();
        await _observer.Handle("partition", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 44UL)]);
    }

    [Fact] void should_not_send_the_caller_as_the_parent() => _received.TraceParent.ShouldBeNull();
}
