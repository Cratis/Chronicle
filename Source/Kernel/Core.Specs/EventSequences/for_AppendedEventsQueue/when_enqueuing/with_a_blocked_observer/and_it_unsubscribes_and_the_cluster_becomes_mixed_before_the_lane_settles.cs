// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_a_blocked_observer;

/// <summary>
/// The lane reports what it dropped only once its delivery in flight has settled. A silo below the held-back delivery floor
/// that joined meanwhile would read an ordinary-leave notice as a spill, so whether to send one is decided when it is sent.
/// </summary>
public class and_it_unsubscribes_and_the_cluster_becomes_mixed_before_the_lane_settles : given.a_blocked_observer_and_a_free_observer
{
    const int Batches = 4;
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();

    protected override IClusterReleases? ClusterReleases
    {
        get
        {
            _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.HeldBackDeliveries, 2)], 0, 0));
            return _releases;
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
        _releases.Summarize().Returns(new ClusterReleaseSummary([(new SemanticVersion(19, 253, 0), 1), (ClusterReleaseBoundary.HeldBackDeliveries, 2)], 0, 0));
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
