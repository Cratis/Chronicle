// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// Repair of an interrupted reactor replay must not discard a replay explicitly queued behind it.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_queued_replay_cannot_take_over_an_ownerless_partition : given.an_observer_with_an_ownerless_partition_replay
{
    /// <inheritdoc/>
    protected override ObserverType TypeOfObserver => ObserverType.Reactor;

    /// <summary>
    /// The ownerless hold passes to a queued replay even if its preparation needs another turn.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_retry_the_queued_replay()
    {
        _observerHandledCountsStorage.GetFor(_observerId, _partition).Returns(
            _ => Task.FromException<IReadOnlyDictionary<EventTypeId, EventCount>>(new InvalidOperationException("count storage unavailable")),
            _ => Task.FromResult<IReadOnlyDictionary<EventTypeId, EventCount>>(new Dictionary<EventTypeId, EventCount>()));

        await _observer.ReplayPartition(_partition);
        await RouteAndRepair();
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();

        await _jobsManager.Received(1).Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(
            Arg.Is<ReplayObserverPartitionRequest>(_ => _.Key == _partition));
    }
}
