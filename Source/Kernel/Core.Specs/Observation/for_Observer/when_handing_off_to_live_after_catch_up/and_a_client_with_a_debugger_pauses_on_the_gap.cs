// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

/// <summary>
/// The handoff delivers the gap to a client running with a debugger, and the handler pauses on a breakpoint past the live
/// subscriber timeout. The partition is not failed: its delivery stays fenced, the cursor stays on the gap, and a catch-up
/// takes the gap over, which waits for the paused delivery before delivering it again.
/// </summary>
public class and_a_client_with_a_debugger_pauses_on_the_gap : given.an_observer_concluding_catch_up_behind_the_tail
{
    static readonly SiloAddress _clientSilo = SiloAddress.FromParsableString("127.0.0.1:11111@1");
    readonly TaskCompletionSource<ObserverSubscriberResult> _paused = new();
    CatchUpObserverRequest? _recovery;
    IEnumerable<DeliveryFence> _fences;

    protected override Observers CreateObserversConfig() => new()
    {
        WriteCoalescingInterval = 0,
        IdleDeactivationAfter = 0,
        DurableSubscriptions = Mode,
        DormantResumeMaxEvents = 4,
        SubscriberTimeout = 1
    };

    async Task Establish()
    {
        _log.AddRange([EventAt(11, "first"), EventAt(12, "second")]);
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(new ObserverKeysForTesting([(Key)"first", (Key)"second"]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(_observerKey, Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);

        _client = _client with { IsRunningWithDebugger = true };
        _connectedClients.GetConnectedClient(Arg.Any<ConnectionId>()).Returns(_client);
        var subscription = await _observer.GetSubscription();
        _observer.SetSubscription(subscription with { SiloAddress = _clientSilo, Targets = [new(_clientSilo, _client)] });

        _reactor.OnNext((Key)"first", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(_paused.Task);
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            _recovery = call.Arg<CatchUpObserverRequest>();
            return Result<JobId, StartJobError>.Success(JobId.New());
        });
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
        _fences = await _observer.GetDeliveryFences();
    }

    void Destroy() => _paused.TrySetCanceled();

    [Fact] void should_not_fail_the_partition() => _failedPartitionsState.Partitions.ShouldBeEmpty();
    [Fact] void should_keep_the_cursor_on_the_gap() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(11UL);
    [Fact] void should_hand_the_gap_to_a_catch_up() => _recovery.ShouldNotBeNull();
    [Fact] void should_keep_the_paused_delivery_fenced() => _fences.Select(_ => _.Partition).ShouldContainOnly([(Key)"first"]);
    [Fact] void should_not_deliver_a_later_partition_beside_it() =>
        _ = _reactor.DidNotReceive().OnNext((Key)"second", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
}
