// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Alerts;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Monads;
using NSubstitute.Extensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

[PerFactSpecificationLifecycle]
public class and_the_client_is_missing_at_handover : given.a_failing_partition_during_a_catch_up_walk
{
    static readonly ConnectedClient _client = new() { ConnectionId = "connection", Version = "1.0.0" };
    readonly IReactorPageObserverSubscriber _reactor = Substitute.For<IReactorPageObserverSubscriber>();
    readonly List<RetryFailedPartitionRequest> _recoveries = [];
    EventSequenceNumber _cursorWhileCheckingTheSkip = EventSequenceNumber.Unavailable;

    protected override bool HeldBackFloorIsReached => true;

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, QuarantineOnFailedPartitionCount = 2 };

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        base.ConfigureProbes(silo);
        silo.AddProbe(_ => _reactor);
    }

    FailedPartition? Failure => _failedPartitionsStorage.State.Partitions.FirstOrDefault(_ => _.Partition == (Key)Partition);

    async Task Establish()
    {
        _reactor.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _deliveredToPartition.AddRange(events.Where(_ => _.Context.EventSourceId.Value == Partition).Select(_ => _.Context.SequenceNumber.Value));
                return ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber);
            });
        _jobsManager.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>()).Returns(call =>
        {
            _recoveries.Add(call.Arg<RetryFailedPartitionRequest>());
            return Result<JobId, StartJobError>.Success(JobId.New());
        });
        _definitionStorage.State = _definitionStorage.State with { Owner = ObserverOwner.Client };
        _observer.SetSubscription(subscription with { Arguments = _client });
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(8UL, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)Partition).Returns(_ =>
        {
            _cursorWhileCheckingTheSkip = _stateStorage.State.NextEventSequenceNumber;
            return (EventSequenceNumber)9UL;
        });
        await ConcludeWithoutClient();
    }

    [Fact]
    public void should_not_start_a_partition_job_without_the_client() => _partitionCatchUps.ShouldBeEmpty();

    [Fact]
    public void should_record_the_first_skipped_position() => (Failure?.EffectiveRetryStart ?? EventSequenceNumber.Unavailable).ShouldEqual((EventSequenceNumber)8UL);

    [Fact]
    public void should_explain_why_recovery_waits() => (Failure?.Deferral?.Reason ?? PartitionDeferralReason.None).ShouldEqual(PartitionDeferralReason.WaitingForClient);

    [Fact]
    public void should_not_advance_the_cursor_before_checking_the_skip() =>
        (_cursorWhileCheckingTheSkip.IsActualValue && _cursorWhileCheckingTheSkip < 13UL).ShouldBeTrue();

    [Fact]
    public async Task should_report_no_partition_failure_for_the_wait()
    {
        ObserverAlertSnapshot? snapshot = null;
        _observerAlerts.Configure().Reconcile(Arg.Any<ObserverAlertSnapshot>()).Returns(call =>
        {
            var report = call.Arg<ObserverAlertSnapshot>();
            snapshot = report;
            return new ObserverAlertReceipt(report.LifecycleId, report.Revision, ObserverAlertReconciliation.Applied);
        });
        await ReportAlerts();
        (snapshot?.FailedPartitions.Any(_ => _.Partition == Partition)).ShouldEqual(false);
    }

    [Fact]
    public void should_not_spend_an_attempt() => (Failure?.AttemptsInCurrentBudget ?? -1).ShouldEqual(0);

    [Fact]
    public async Task should_leave_the_partition_out_of_the_next_walk()
    {
        await SubscribeWithLaterEvent();
        _skippedByWalk.ShouldContain((Key)Partition);
    }

    [Fact]
    public async Task should_still_owe_the_skipped_event_after_the_later_walk()
    {
        await SubscribeWithLaterEvent();
        await _observer.ReportHandledEvents((Key)Partition, new Dictionary<EventTypeId, EventCount> { [event_type.Id] = 1 }, JobStepId.New(), 14UL);
        await _observer.CaughtUp(_walks[^1].Job, 14UL, 14UL);
        (Failure?.EffectiveRetryStart == 8UL || _recoveries.Exists(_ => _.Key == (Key)Partition && _.FromSequenceNumber == 8UL)).ShouldBeTrue();
    }

    [Fact]
    public async Task should_not_deliver_a_later_live_event_ahead_of_the_skip_after_a_crash()
    {
        await Crash(keepReminders: true);
        await Subscribe();
        await _silo.TimerRegistry.FireAllAsync();
        Append(14UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
        _deliveredToPartition.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_automatically_clear_the_deferral_when_recovery_succeeds(bool restart)
    {
        if (restart) await Crash(keepReminders: true);
        await Subscribe();
        await _silo.TimerRegistry.FireAllAsync();
        var request = _recoveries.Find(_ => _.FromSequenceNumber == 8UL);
        if (request is not null)
        {
            await _observer.FailedPartitionRecovered(request.Key, 9UL, 12UL, request.EpisodeId, request.DeferralId, request.FromSequenceNumber, request.RecoveryToken);
        }

        (request is not null && Failure is null).ShouldBeTrue();
    }

    [Fact]
    public async Task should_not_quarantine_the_observer_when_a_real_failure_follows_a_disconnect()
    {
        for (var disconnect = 0; disconnect < 2; disconnect++)
        {
            Append((ulong)(14 + disconnect), "other");
            await Subscribe();
            await StartWalk();
            _observer.SetSubscription(subscription);
            var tail = _log[^1].Context.SequenceNumber;
            await _observer.CaughtUp(_walks[^1].Job, tail, tail);
        }

        await Subscribe();
        await _observer.PartitionFailed((Key)"other", 12UL, ["Handler failed"], string.Empty);
        (await _observer.IsObserverQuarantined()).ShouldBeFalse();
    }

    [Fact]
    public async Task should_keep_the_earlier_retry_position_after_the_next_walk()
    {
        await SubscribeWithLaterEvent();
        await _observer.CaughtUp(_walks[^1].Job, 14UL, 14UL);
        (Failure?.EffectiveRetryStart ?? EventSequenceNumber.Unavailable).ShouldEqual((EventSequenceNumber)8UL);
    }

    [Fact]
    public async Task should_replace_the_wait_with_the_first_handler_failure()
    {
        await FailTheFirstRetry();
        (Failure is { Deferral: null }).ShouldBeTrue();
    }

    [Fact]
    public async Task should_spend_one_attempt_on_the_first_handler_failure()
    {
        await FailTheFirstRetry();
        (Failure?.AttemptsInCurrentBudget ?? -1).ShouldEqual(1);
    }

    [Fact]
    public async Task should_retry_the_first_handler_failure()
    {
        await Subscribe();
        await _silo.TimerRegistry.FireAllAsync();
        var request = _recoveries.Find(_ => _.FromSequenceNumber == 8UL);
        if (request is not null)
        {
            await _observer.PartitionFailed(request.Key, 9UL, ["Handler failed"], string.Empty, FailureKind.Handling, request.EpisodeId, request.DeferralId);
            await Crash(keepReminders: true);
            await Subscribe();
            await _silo.TimerRegistry.FireAllAsync();
        }

        _recoveries.Exists(_ => _.DeferralId is null && _.FromSequenceNumber == 8UL).ShouldBeTrue();
    }

    async Task FailTheFirstRetry()
    {
        await Subscribe();
        await _silo.TimerRegistry.FireAllAsync();
        var request = _recoveries.Find(_ => _.FromSequenceNumber == 8UL);
        if (request is not null)
        {
            await _observer.PartitionFailed(request.Key, 9UL, ["Handler failed"], string.Empty, FailureKind.Handling, request.EpisodeId, request.DeferralId);
        }
    }

    async Task ConcludeWithoutClient()
    {
        _observer.SetSubscription(subscription);
        await ConcludeWalk();
    }

    Task Subscribe() => _observer.Subscribe<IReactorPageObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client);

    async Task SubscribeWithLaterEvent()
    {
        Append(14UL, Partition);
        await Subscribe();
        await StartWalk();
    }
}
