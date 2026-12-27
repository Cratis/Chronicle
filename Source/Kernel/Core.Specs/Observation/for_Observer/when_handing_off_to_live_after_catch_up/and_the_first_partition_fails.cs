// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_first_partition_fails : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly JobId _recoveryJob = JobId.New();
    CatchUpObserverRequest? _recovery;
    EventSequenceNumber _nextAfterFailure;
    EventSequenceNumber _nextAfterRetry;
    AppendedEvent[] _handoffDeliveries;

    void Establish()
    {
        _log.AddRange([EventAt(11, "first"), EventAt(12, "second"), EventAt(13, "first")]);
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(new ObserverKeysForTesting([(Key)"first", (Key)"second"]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(_observerKey, Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);
        _reactor.OnNext((Key)"first", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(
            _ => ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "failed"),
            call =>
            {
                var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _delivered.AddRange(events);
                return ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber);
            });
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            _recovery = call.Arg<CatchUpObserverRequest>();
            return Result<JobId, StartJobError>.Success(_recoveryJob);
        });
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
        _nextAfterFailure = (await _observer.GetState()).NextEventSequenceNumber;
        _handoffDeliveries = [.. _delivered];

        // The retry job reads only the first partition. Report its real result before the other partition's catch-up step runs.
        await _observer.TryStartRecoverJobForFailedPartition("first");
        var request = _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Last();
        var retry = await _reactor.OnNext("first", [_log[0], _log[2]], new(_client));
        await _observer.FailedPartitionRecovered("first", retry.LastSuccessfulObservation, 13UL, request.EpisodeId, request.DeferralId, request.FromSequenceNumber, request.RecoveryToken);
        _nextAfterRetry = (await _observer.GetState()).NextEventSequenceNumber;

        if (_recovery is { } recovery)
        {
            // The jobs manager is a substitute: simulate its second-partition step reading the range it acquired.
            var events = _log.Where(_ => _.Context.SequenceNumber >= recovery.FromEventSequenceNumber && _.Context.EventSourceId == "second").ToArray();
            if (events.Length > 0) await _reactor.OnNext("second", events, new(_client));
        }
    }

    [Fact] void should_not_dispatch_a_later_partition_in_the_handoff() => _handoffDeliveries.ShouldBeEmpty();
    [Fact] void should_preserve_the_failed_position_for_recovery() => _nextAfterFailure.Value.ShouldEqual(11UL);
    [Fact] void should_not_let_the_first_partitions_retry_skip_the_second() => _nextAfterRetry.Value.ShouldEqual(12UL);
    [Fact] void should_deliver_the_second_partition_without_another_append() => _delivered.ShouldEqual([_log[0], _log[2], _log[1]]);
}
