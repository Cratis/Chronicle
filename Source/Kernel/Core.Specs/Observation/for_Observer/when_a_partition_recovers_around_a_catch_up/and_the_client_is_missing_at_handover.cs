// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_client_is_missing_at_handover : given.a_failing_partition_during_a_catch_up_walk
{
    static readonly ConnectedClient _client = new() { ConnectionId = "connection", Version = "1.0.0" };
    readonly IReactorPageObserverSubscriber _reactor = Substitute.For<IReactorPageObserverSubscriber>();
    bool _startedWithoutClient;

    protected override bool HeldBackFloorIsReached => true;

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        base.ConfigureProbes(silo);
        silo.AddProbe(_ => _reactor);
    }

    async Task Establish()
    {
        _reactor.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _deliveredToPartition.AddRange(events.Select(_ => _.Context.SequenceNumber.Value));
                return ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber);
            });
        _definitionStorage.State = _definitionStorage.State with { Owner = ObserverOwner.Client };
        _observer.SetSubscription(subscription with { Arguments = _client });
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _observer.SetSubscription(subscription);
        await ConcludeWalk();
        _startedWithoutClient = _partitionCatchUps.Count != 0;
    }

    async Task Because()
    {
        await _observer.Subscribe<IReactorPageObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client);
        await _silo.TimerRegistry.FireAllAsync();
        if (_partitionCatchUps.SingleOrDefault() is { } catchUp)
        {
            // Drive the requested partition job from the log before its completion hands live delivery back.
            var replayed = _log.Where(_ => _.Context.EventSourceId == (EventSourceId)Partition && _.Context.SequenceNumber >= catchUp.FromSequenceNumber).ToArray();
            if (replayed.Length > 0)
            {
                var result = await _reactor.OnNext(catchUp.Key, replayed, new(_client));
                await _observer.PartitionCaughtUp(catchUp.Key, result.LastSuccessfulObservation, replayed[^1].Context.SequenceNumber, catchUp.OwnershipEpoch);
            }
        }

        Append(13UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
    }

    [Fact] void should_not_start_the_partition_catch_up_without_a_client() => _startedWithoutClient.ShouldBeFalse();

    [Fact] void should_resume_the_partition_before_delivering_later_live_events_without_a_new_walk()
    {
        Assert.Single(_walks);
        var catchUp = Assert.Single(_partitionCatchUps);
        catchUp.Key.ShouldEqual((Key)Partition);
        catchUp.FromSequenceNumber.ShouldEqual((EventSequenceNumber)8UL);
        _deliveredToPartition.ShouldEqual([9UL, 13UL]);
    }
}
