// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_live_delivery_does_not_answer;

public class and_the_client_runs_with_a_debugger : given.a_client_observer_with_an_unanswered_live_delivery
{
    Task Because() => HandleTheDelivery();

    protected override bool RunsWithDebugger => true;

    [Fact] void should_not_fail_the_partition() => _failedPartitionsState.Partitions.ShouldBeEmpty();

    [Fact] void should_deliver_the_batch_once() =>
        _ = _reactor.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());

    [Fact] void should_hand_the_batch_to_a_partition_catch_up() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == Partition && _.FromSequenceNumber == DeliveredEvent));

    [Fact]
    async Task should_fence_the_paused_delivery_for_as_long_as_its_call_can_run()
    {
        var fence = (await _observer.GetDeliveryFences()).Single();
        fence.Partition.ShouldEqual(Partition);
        fence.Targets.Single().ConnectionId.ShouldEqual(_client.ConnectionId.Value);
        (fence.ReleaseBy > DateTimeOffset.UtcNow + ObserverSubscriberResponseTimeout.Ceiling - TimeSpan.FromMinutes(1)).ShouldBeTrue();
    }
}
