// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The replay read partition Q through event 9 and partition R only through event 4, so event 5 of R still has to be read (#7336).
/// </summary>
public class and_it_read_a_discarded_event : given.an_observer_with_skip_detection
{
    HeldBackPartition[] _storedBeforeReplay;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Suspended };
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL), new DiscardedLiveDelivery("R", 5UL, 5UL)]);
        _storedBeforeReplay = [.. _stateStorage.State.HeldBackDeliveries ?? []];
    }

    async Task Because() => await _observer.ReplayedSuccessfullySince(
        9UL,
        new Dictionary<Key, EventSequenceNumber> { ["Q"] = 9UL, ["R"] = 4UL },
        [event_type],
        DateTimeOffset.UtcNow);

    [Fact] void should_have_held_back_both_partitions() => _storedBeforeReplay.Length.ShouldEqual(2);
    [Fact] void should_only_keep_the_event_it_did_not_read() => _stateStorage.State.HeldBackDeliveries!.Select(_ => _.Partition).ShouldEqual([(Key)"R"]);
    [Fact] void should_not_catch_up_the_partition_it_read() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments())
        .OfType<CatchUpObserverPartitionRequest>().Any(_ => _.Key == (Key)"Q").ShouldBeFalse();
}
