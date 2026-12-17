// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_a_blocked_observer;

/// <summary>
/// A silo from before the held-back delivery floor would read an ordinary-leave notice as a spill and may replay an event
/// partition recovery already handled, so below the floor leaving keeps the behavior from before the notice existed.
/// </summary>
public class and_it_unsubscribes_in_a_mixed_release_cluster : given.a_blocked_observer_and_a_free_observer
{
    const int Batches = 4;

    protected override IClusterReleases? ClusterReleases
    {
        get
        {
            var releases = Substitute.For<IClusterReleases>();
            releases.Summarize().Returns(new ClusterReleaseSummary([(new SemanticVersion(19, 253, 0), 1), (new SemanticVersion(19, 254, 0), 1)], 0, 0));
            return releases;
        }
    }

    async Task Because()
    {
        // The first delivery is in flight before the rest are routed, so they queue behind it instead of joining it.
        await _queue.Enqueue([EventFor("partition")]);
        await WaitTill(() => !_blockedObserverHandled.IsEmpty);
        for (var batch = 1; batch < Batches; batch++)
        {
            await _queue.Enqueue([EventFor("partition")]);
        }

        await WaitTill(() => FreeObserverEventCount == Batches);
        await _queue.Unsubscribe(_blockedObserverKey);
        _release.SetResult();

        // A lane for the returning observer waits for the closed one, so this delivery shows the closed lane has settled.
        await _queue.Subscribe(_blockedObserverKey, [_eventType]);
        await _queue.Enqueue([EventFor("partition")]);
        await WaitTill(() => _blockedObserverHandled.Count == 2);
        await _queue.AwaitQueueDepletion();
    }

    [Fact] void should_complete_only_the_delivery_in_flight_before_leaving_and_the_one_after_returning() => _blockedObserverHandled.Count.ShouldEqual(2);
    [Fact] void should_not_tell_the_observer_about_the_dropped_deliveries() => _blockedObserver.DidNotReceive().LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>());
}
