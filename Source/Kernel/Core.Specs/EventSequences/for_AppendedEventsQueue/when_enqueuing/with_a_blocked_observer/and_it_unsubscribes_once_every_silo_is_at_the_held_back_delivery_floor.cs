// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_a_blocked_observer;

/// <summary>
/// Once every silo reads ordinary-leave notices, leaving tells the observer the exact positions it dropped, so it can
/// repair any a partition job moved its cursor past.
/// </summary>
public class and_it_unsubscribes_once_every_silo_is_at_the_held_back_delivery_floor : given.a_blocked_observer_and_a_free_observer
{
    const int Batches = 4;
    readonly List<DiscardedLiveDelivery> _notices = [];

    protected override IClusterReleases? ClusterReleases
    {
        get
        {
            var releases = Substitute.For<IClusterReleases>();
            releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.HeldBackDeliveries, 2)], 0, 0));
            return releases;
        }
    }

    void Establish() =>
        _blockedObserver
            .When(_ => _.LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>()))
            .Do(callInfo =>
            {
                lock (_notices)
                {
                    _notices.AddRange(callInfo.Arg<IReadOnlyList<DiscardedLiveDelivery>>());
                }
            });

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
    [Fact] void should_report_the_dropped_deliveries_for_the_partition() => _notices.ShouldEachConformTo(_ => _.Partition == (Key)"partition");
    [Fact] void should_ask_to_check_exactly_the_dropped_positions() => _notices.SelectMany(_ => _.CheckPartitionJobAdvanceFor ?? []).ShouldContainOnly(new EventSequenceNumber(1), new EventSequenceNumber(2), new EventSequenceNumber(3));
}
