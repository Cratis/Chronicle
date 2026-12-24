// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Jobs;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_key_store_cannot_answer;

[PerFactSpecificationLifecycle] // Two facts continue from the recovered state with a further call.
public class and_the_observer_recovers : given.an_observer_with_subscription
{
    const string Partition = "private-subject";
    readonly given.RecordingObserverLogger _recorded = new();
    Concepts.Observation.FailedPartition _failure;

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, MaxRetryAttempts = 2, QuarantineOnFailedPartitionCount = 1 };

    protected override ILogger<Observer> CreateLogger() => _recorded;

    async Task Establish()
    {
        var reason = new ProtectedContentUnavailable("my-event", 42UL).Message;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await _observer.PartitionFailed(Partition, 42UL, [reason], string.Empty, FailureKind.ProtectedContentUnavailable);
        }

        _failure = _failedPartitionsState.Partitions.Single();
    }

    Task Because() => _observer.ReceiveReminder(Observer.PartitionReminderName(_failure.Id), default);

    [Fact] void should_not_park_the_partition() => _failure.IsQuarantined.ShouldBeFalse();
    [Fact] void should_not_quarantine_the_observer() => _stateStorage.State.RunningState.ShouldNotEqual(ObserverRunningState.Quarantined);
    [Fact] void should_spend_no_budget() => _failure.AttemptsInCurrentBudget.ShouldEqual(0);
    [Fact] void should_name_the_key_store_as_reason() => _failure.LastAttempt.Messages.Single().ShouldContain("key store");
    [Fact] void should_warn_without_the_subject() => _recorded.Warnings.Where(_ => _.Contains("key store")).ShouldNotBeEmpty();
    [Fact] void should_keep_the_subject_out_of_that_warning() => _recorded.Warnings.Any(_ => _.Contains("key store") && _.Contains(Partition)).ShouldBeFalse();
    [Fact] void should_retry_without_a_manual_step() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());

    [Fact]
    async Task should_resolve_the_partition_when_the_retry_succeeds()
    {
        await _observer.FailedPartitionRecovered((Key)Partition, 42UL);

        _failedPartitionsState.Partitions.ShouldBeEmpty();
    }

    [Fact]
    async Task should_still_deliver_another_partition()
    {
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(Task.FromResult(ObserverSubscriberResult.Ok(43UL)));

        await _observer.Handle("other", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(EventType.Unknown, 43UL)]);

        await _subscriber.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    }
}
