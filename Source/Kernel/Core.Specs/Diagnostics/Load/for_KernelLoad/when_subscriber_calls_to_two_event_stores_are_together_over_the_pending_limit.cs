// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Diagnostics.Load.for_KernelLoad;

public class when_subscriber_calls_to_two_event_stores_are_together_over_the_pending_limit : given.a_kernel_load
{
    void Because()
    {
        var tracker = (IPendingCallTracker)_load;
        foreach (var store in new[] { "store-a", "store-b" })
        {
            var subject = new PendingCallSubject("observer", ObserverType.Reactor, store, "namespace");
            tracker.BeginPending("IObserverSubscriber", string.Empty, subject, "OnNext", "observer");
            tracker.BeginPending("IObserverSubscriber", string.Empty, subject, "OnNext", "observer");
        }
    }

    [Fact] void should_degrade() => _load.Status.ShouldEqual(KernelLoadStatus.Degraded);
}
