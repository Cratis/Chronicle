// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_after_a_missed_event.given;

/// <summary>
/// A client reactor without page delivery, whose next event was recorded as handled but never delivered to it.
/// </summary>
public class a_reactor_that_missed_an_event : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    IReactorObserverSubscriber? _reactor;
    protected bool _deliveredBeforeTheReplay;
    protected bool _failedBeforeTheReplay;
    protected EventSequenceNumber _lastHandledBeforeTheReplay;
    protected EventSequenceNumber _nextBeforeTheReplay;

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        _reactor ??= Substitute.For<IReactorObserverSubscriber>();
        _subscriber = _reactor;
        silo.AddProbe(_ => _reactor);
    }

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        subscription = new(_observerId, _observerKey, [EventType.Unknown], typeof(IReactorObserverSubscriber), SiloAddress.Zero, new ConnectedClient { ConnectionId = "A" });
        _observer.SetSubscription(subscription);

        _events.Append(42, partition.Value.ToString()!);
        _events.Append(43, partition.Value.ToString()!);

        // This is the state the previous version left behind: a retry that started at 44 before that event existed read nothing,
        // and reported 44 as handled. The event stored there afterwards was then skipped by live delivery.
        await _observer.PartitionFailed(partition, 44UL, ["earlier failure"], string.Empty, FailureKind.Handling);
        _jobsManager.ClearReceivedCalls();
        await _observer.TryStartRecoverJobForFailedPartition(partition);
        var retry = StartedRequests<RetryFailedPartitionRequest>().Single();
        await _observer.FailedPartitionRecovered(partition, 44UL, EventSequenceNumber.Unavailable, retry.EpisodeId, retry.DeferralId, retry.FromSequenceNumber, retry.RecoveryToken);

        // This version keeps its position after such a retry, so the position the previous version stored is set directly.
        ObserverHasMovedTo(45);
        await AppendAndDeliver(44, partition);

        _deliveredBeforeTheReplay = _receivedByHealthyClient.Contains(44UL);
        _failedBeforeTheReplay = IsFailed(partition);
        _lastHandledBeforeTheReplay = _stateStorage.State.LastHandledEventSequenceNumber;
        _nextBeforeTheReplay = _stateStorage.State.NextEventSequenceNumber;

        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
    }
}
