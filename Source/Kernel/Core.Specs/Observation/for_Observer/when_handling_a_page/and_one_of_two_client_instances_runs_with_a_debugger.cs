// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

/// <summary>
/// Two client instances serve the subscription, and one of them runs with a debugger. The debugger policy follows the
/// instance a partition is delivered to: the partitions of the other instance are paged as usual, while those of the
/// debugged instance are delivered one at a time, which is how a delivery paused on a breakpoint is fenced.
/// </summary>
public class and_one_of_two_client_instances_runs_with_a_debugger : given.an_observer_with_a_page_subscriber
{
    const int Partitions = 12;
    const string Debugged = "debugged";
    readonly List<IReadOnlyList<ObserverPartitionBatch>> _pages = [];
    readonly List<Key> _deliveredOneAtATime = [];
    readonly RoundRobinObserverSubscriberSelector _selector = new();

    void Establish()
    {
        subscription = subscription with
        {
            Targets =
            [
                new ObserverSubscriberTarget(SiloAddress.Zero, new ConnectedClient { ConnectionId = new ConnectionId(Debugged), IsRunningWithDebugger = true }),
                new ObserverSubscriberTarget(SiloAddress.Zero, new ConnectedClient { ConnectionId = new ConnectionId("normal") })
            ]
        };
        _observer.SetSubscription(subscription);
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var page = call.Arg<IReadOnlyList<ObserverPartitionBatch>>();
                _pages.Add(page);
                return new ObserverPageResult(page.ToDictionary(_ => _.Partition, _ => ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber)));
            });
        _pageSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                _deliveredOneAtATime.Add(call.Arg<Key>());
                return ObserverSubscriberResult.Ok(call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber);
            });
    }

    async Task Because() => await _observer.HandlePage(
    [
        .. Enumerable.Range(0, Partitions).Select(index => new ObserverPartitionBatch((Key)$"partition-{index}", [EventAt(10UL + (ulong)index)]))
    ]);

    [Fact] void should_page_the_instance_without_a_debugger() => _pages.ShouldNotBeEmpty();
    [Fact] void should_not_page_the_debugged_instance() => _pages.SelectMany(_ => _).ShouldEachConformTo(batch => InstanceOf(batch.Partition) != Debugged);
    [Fact] void should_deliver_only_the_debugged_partitions_one_at_a_time() => _deliveredOneAtATime.ShouldEachConformTo(partition => InstanceOf(partition) == Debugged);
    [Fact] void should_deliver_every_debugged_partition() =>
        _deliveredOneAtATime.Count.ShouldEqual(Enumerable.Range(0, Partitions).Count(index => InstanceOf($"partition-{index}") == Debugged));
    [Fact] void should_move_the_cursor_past_every_partition() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)22UL);
    [Fact] void should_not_fail_any_partition() => _failedPartitionsState.Partitions.ShouldBeEmpty();

    string InstanceOf(Key partition) => _selector.Select(subscription, partition).ConnectedClient!.ConnectionId.Value;
}
